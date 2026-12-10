# 💰 AI Expense Tracker

A full-stack expense management application built with **ASP.NET Core Web API** and **Angular**, with AI features powered by **OpenAI or Azure OpenAI**: automatic expense categorization and a **RAG** (retrieval-augmented generation) assistant that answers questions about your receipts, bank statements and expenses, citing its sources.

> Built to demonstrate end-to-end full-stack development: secure REST API design, JWT authentication, Entity Framework Core data access, LLM integration with structured output, a RAG pipeline (PDF parsing, chunking, embeddings, vector search), a responsive Angular front-end, automated tests and Docker.

![Screenshot](docs/screenshot.png)

---

## ✨ Features

- 🔐 **JWT authentication** — register / login with hashed passwords (PBKDF2)
- 💸 **Expense CRUD** — create, read, update, and delete expenses
- 🏷️ **Categories** — organise spending (Food, Travel, Bills, etc.)
- ✨ **AI auto-categorization** — leave the category on *Auto* and OpenAI / Azure OpenAI picks it from the title, using a strict JSON schema so only valid categories come back
- 📄 **Document upload** — upload receipts and bank statements as PDFs; they are parsed, chunked, embedded and stored for semantic search
- 💬 **Ask my expenses (RAG)** — ask questions in plain English; answers are grounded in your documents and expense records, with numbered sources (file and page)
- 📊 **Monthly summary** — total spend and breakdown by category
- 🔒 **Per-user data** — every user sees and searches only their own expenses and documents
- 🧪 **Tests** — xUnit unit tests and API integration tests (WebApplicationFactory)
- 🐳 **Docker** — one command runs the API and the Angular app
- 📱 **Responsive UI** — works on desktop and mobile

---

## 🛠️ Tech Stack

| Layer | Technology |
|-------|-----------|
| **Back-End** | ASP.NET Core 8 (Minimal API), C# |
| **AI** | OpenAI .NET SDK, Azure OpenAI (`Azure.AI.OpenAI`), `gpt-4o-mini`, `text-embedding-3-small` |
| **RAG** | PdfPig (PDF text extraction), overlapping text chunking, embeddings, cosine-similarity vector search |
| **Data** | Entity Framework Core, SQLite |
| **Auth** | JWT Bearer tokens, PBKDF2 password hashing |
| **API Docs** | Swagger / OpenAPI |
| **Front-End** | Angular 19 (standalone components, signals), TypeScript, RxJS |
| **Testing** | xUnit, ASP.NET Core integration tests |
| **DevOps** | Docker, Docker Compose, nginx |

---

## 🧠 How the AI works

### Providers

The API talks to **OpenAI** or **Azure OpenAI** through one service (`backend/Ai/OpenAiService.cs`); `AzureOpenAIClient` derives from `OpenAIClient`, so only client creation differs. The provider is chosen from configuration:

| Setting present | Provider used |
|---|---|
| `AI:AzureOpenAI:Endpoint` + `AI:AzureOpenAI:ApiKey` | Azure OpenAI |
| `AI:OpenAI:ApiKey` | OpenAI |
| no key | **Offline** — keyword categorization and keyword-vector search, no generated answers (for local development and tests, so nothing needs a paid key) |

`AI:Provider` can force one of `OpenAI`, `AzureOpenAI` or `Offline`. The active provider is shown as a badge in the app.

### Auto-categorization (structured output)

`POST /api/expenses` with `category: "Auto"` calls the chat model with a **JSON schema** whose `category` field is an enum of the allowed categories (strict mode). The reply is validated again before saving, and any AI failure falls back to `General`, so adding an expense never fails because of the AI.

### RAG pipeline

```
Upload PDF ─► PdfPig text per page ─► chunks (~800 chars, 150 overlap, word boundaries)
          ─► embeddings (text-embedding-3-small) ─► SQLite (float32 blobs, per user)

Question ─► embedding ─► cosine similarity over the user's chunks ─► top 4 chunks
         + the user's expense records (this month's totals + recent expenses)
         ─► chat model: "answer only from these numbered passages and cite them"
         ─► answer + sources [1] file, page …
```

- Search is scoped to the signed-in user, so one user's documents never reach another user's answers.
- Embeddings are unit-length, so cosine similarity is a dot product. For personal-scale data an in-memory scan is fast; at larger scale the same `RagService` would swap in a vector database (Azure AI Search, pgvector).
- Scanned (image-only) PDFs have no text layer and are rejected with a clear message (OCR is not included).

---

## 🚀 Getting Started

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Node.js 20+](https://nodejs.org/) and Angular CLI (`npm i -g @angular/cli`)
- Optional: an OpenAI API key or an Azure OpenAI resource (the app runs in Offline mode without one)

### 1. Add an AI key (optional)

Keys are kept out of source control with **user-secrets**:

```bash
cd backend
# OpenAI
dotnet user-secrets set "AI:OpenAI:ApiKey" "sk-..."

# or Azure OpenAI
dotnet user-secrets set "AI:AzureOpenAI:Endpoint" "https://<resource>.openai.azure.com/"
dotnet user-secrets set "AI:AzureOpenAI:ApiKey" "<key>"
dotnet user-secrets set "AI:AzureOpenAI:ChatDeployment" "gpt-4o-mini"
dotnet user-secrets set "AI:AzureOpenAI:EmbeddingDeployment" "text-embedding-3-small"
```

### 2. Run the backend
```bash
cd backend
dotnet restore
dotnet run
```
API runs at `http://localhost:5080` · Swagger UI at `http://localhost:5080/swagger`
The SQLite database (`expenses.db`) is created automatically on first run; databases from older versions get the new AI tables added automatically.

### 3. Run the frontend
```bash
cd frontend
npm install
ng serve
```
App runs at `http://localhost:4200`. Try it with the sample PDFs in [`samples/`](samples/).

### Or run everything with Docker
```bash
cp .env.example .env      # optional: add your OpenAI / Azure OpenAI key
docker compose up --build
```
App at `http://localhost:4200`, API and Swagger at `http://localhost:5080/swagger`.

### Run the tests
```bash
dotnet test tests/ExpenseTracker.Tests
```
Tests use the Offline provider and a temporary database, so they never call a paid API.

---

## 📚 API Endpoints

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| POST | `/api/auth/register` | — | Create an account |
| POST | `/api/auth/login` | — | Log in, returns a JWT |
| GET | `/api/expenses` | ✅ | List the current user's expenses |
| POST | `/api/expenses` | ✅ | Add an expense (`category: "Auto"` = AI picks it) |
| PUT | `/api/expenses/{id}` | ✅ | Update an expense |
| DELETE | `/api/expenses/{id}` | ✅ | Delete an expense |
| GET | `/api/expenses/summary` | ✅ | Monthly total + category breakdown |
| GET | `/api/ai/status` | ✅ | Active AI provider |
| POST | `/api/ai/categorize` | ✅ | Suggest a category for a title |
| POST | `/api/ai/documents` | ✅ | Upload a PDF (multipart, max 10 MB) for RAG |
| GET | `/api/ai/documents` | ✅ | List the current user's documents |
| DELETE | `/api/ai/documents/{id}` | ✅ | Delete a document and its chunks |
| POST | `/api/ai/ask` | ✅ | Ask a question; returns the answer and its sources |

---

## ☁️ Deploying to Azure App Service

The API image runs on Azure App Service for Containers:

```bash
az acr create -g <rg> -n <registry> --sku Basic
az acr build -r <registry> -t expense-tracker-api:latest ./backend
az appservice plan create -g <rg> -n expense-plan --is-linux --sku B1
az webapp create -g <rg> -p expense-plan -n <app-name> \
  --deployment-container-image-name <registry>.azurecr.io/expense-tracker-api:latest
az webapp config appsettings set -g <rg> -n <app-name> --settings \
  WEBSITES_PORT=8080 \
  AI__AzureOpenAI__Endpoint=https://<resource>.openai.azure.com/ \
  AI__AzureOpenAI__ApiKey=<key> \
  Jwt__SigningKey=<a long random secret>
```
Give the web app pull access to the registry (a managed identity with the AcrPull role, or the registry's admin credentials). Set `ConnectionStrings__Default` to a path on persistent storage (for example `/home/data/expenses.db`), and point the front end's API URL at the App Service host.

---

## 🗺️ Roadmap

- [ ] Budget limits with alerts
- [ ] Export to CSV / PDF
- [ ] Charts (spending trends over time)
- [ ] Recurring expenses
- [ ] Dark mode
- [ ] OCR for scanned receipts
- [ ] Turn bank-statement lines into expenses automatically

---

## 📄 License

MIT © Abhishek Raj
