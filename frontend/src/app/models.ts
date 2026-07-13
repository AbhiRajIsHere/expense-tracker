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
