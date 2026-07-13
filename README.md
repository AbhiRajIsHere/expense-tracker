# 💰 Expense Tracker

A full-stack expense management application built with **ASP.NET Core Web API** and **Angular**. Users can register, log in, and track their expenses with categories and monthly summaries.

> Built to demonstrate end-to-end full-stack development: secure REST API design, JWT authentication, Entity Framework Core data access, and a responsive Angular front-end.

---

## ✨ Features

- 🔐 **JWT authentication** — register / login with hashed passwords (PBKDF2)
- 💸 **Expense CRUD** — create, read, update, and delete expenses
- 🏷️ **Categories** — organise spending (Food, Travel, Bills, etc.)
- 📊 **Monthly summary** — total spend and breakdown by category
- 🔒 **Per-user data** — every user sees only their own expenses
- 📱 **Responsive UI** — works on desktop and mobile

---

## 🛠️ Tech Stack

| Layer | Technology |
|-------|-----------|
| **Back-End** | ASP.NET Core 8 (Minimal API), C# |
| **Data** | Entity Framework Core, SQLite |
| **Auth** | JWT Bearer tokens, PBKDF2 password hashing |
| **API Docs** | Swagger / OpenAPI |
| **Front-End** | Angular (standalone components), TypeScript, RxJS |

---

## 🚀 Getting Started

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Node.js 20+](https://nodejs.org/) and Angular CLI (`npm i -g @angular/cli`)

### 1. Run the backend
```bash
cd backend
dotnet restore
dotnet run
```
API runs at `http://localhost:5080` · Swagger UI at `http://localhost:5080/swagger`
The SQLite database (`expenses.db`) is created automatically on first run.

### 2. Run the frontend
```bash
cd frontend
npm install
ng serve
```
App runs at `http://localhost:4200`.

---

## 📚 API Endpoints

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| POST | `/api/auth/register` | — | Create an account |
| POST | `/api/auth/login` | — | Log in, returns a JWT |
| GET | `/api/expenses` | ✅ | List the current user's expenses |
| POST | `/api/expenses` | ✅ | Add an expense |
| PUT | `/api/expenses/{id}` | ✅ | Update an expense |
| DELETE | `/api/expenses/{id}` | ✅ | Delete an expense |
| GET | `/api/expenses/summary` | ✅ | Monthly total + category breakdown |

---

## 🗺️ Roadmap

- [ ] Budget limits with alerts
- [ ] Export to CSV / PDF
- [ ] Charts (spending trends over time)
- [ ] Recurring expenses
- [ ] Dark mode

---

## 📄 License

MIT © Abhishek Raj
