import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AssistantComponent } from './assistant.component';
import { AuthService } from './auth.service';
import { ExpenseService } from './expense.service';
import { Expense, Summary } from './models';

@Component({
  selector: 'app-root',
  imports: [FormsModule, DatePipe, DecimalPipe, AssistantComponent],
  templateUrl: './app.component.html',
  styleUrl: './app.component.css',
})
export class AppComponent {
  auth = inject(AuthService);
  private expenseApi = inject(ExpenseService);

  // --- auth form state ---
  mode = signal<'login' | 'register'>('login');
  email = '';
  password = '';
  authError = signal<string | null>(null);

  // --- expense state ---
  expenses = signal<Expense[]>([]);
  summary = signal<Summary | null>(null);

  // --- new-expense form ---
  title = '';
  amount: number | null = null;
  // 'Auto' lets the API pick the category with OpenAI / Azure OpenAI.
  category = 'Auto';
  categories = ['Food', 'Travel', 'Bills', 'Shopping', 'Health', 'General'];

  constructor() {
    if (this.auth.isLoggedIn()) this.refresh();
  }

  submitAuth(): void {
    this.authError.set(null);
    const req =
      this.mode() === 'login'
        ? this.auth.login(this.email, this.password)
        : this.auth.register(this.email, this.password);

    req.subscribe({
      next: () => {
        this.password = '';
        this.refresh();
      },
      error: (err) =>
        this.authError.set(
          err?.error ?? 'Authentication failed. Check your details.'
        ),
    });
  }

  addExpense(): void {
    if (!this.title.trim() || !this.amount) return;
    this.expenseApi
      .add({
        title: this.title.trim(),
        amount: this.amount,
        category: this.category,
        date: new Date().toISOString(),
      })
      .subscribe(() => {
        this.title = '';
        this.amount = null;
        this.category = 'Auto';
        this.refresh();
      });
  }

  deleteExpense(id: number): void {
    this.expenseApi.remove(id).subscribe(() => this.refresh());
  }

  logout(): void {
    this.auth.logout();
    this.expenses.set([]);
    this.summary.set(null);
  }

  private refresh(): void {
    this.expenseApi.list().subscribe((e) => this.expenses.set(e));
    this.expenseApi.summary().subscribe((s) => this.summary.set(s));
  }
}
