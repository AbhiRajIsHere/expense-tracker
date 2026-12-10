export interface AuthResponse {
  token: string;
  email: string;
}

export interface Expense {
  id: number;
  title: string;
  amount: number;
  category: string;
  date: string;
}

export interface ExpenseRequest {
  title: string;
  amount: number;
  category: string;
  date: string;
}

export interface CategoryTotal {
  category: string;
  total: number;
}

export interface Summary {
  monthTotal: number;
  byCategory: CategoryTotal[];
}

// ---------- AI ----------
export interface AiStatus {
  provider: 'OpenAI' | 'AzureOpenAI' | 'Offline';
  usesRealModel: boolean;
}

export interface CategorizeResponse {
  category: string;
  provider: string;
}

export interface UserDocument {
  id: number;
  fileName: string;
  pageCount: number;
  chunkCount: number;
  uploadedAt: string;
}

export interface AskSource {
  ref: number;
  type: 'document' | 'expenses';
  title: string;
  page: number | null;
  snippet: string;
  score: number | null;
}

export interface AskResponse {
  answer: string;
  sources: AskSource[];
  provider: string;
}
