import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Expense, ExpenseRequest, Summary } from './models';

const API = 'http://localhost:5080/api/expenses';

@Injectable({ providedIn: 'root' })
export class ExpenseService {
  private http = inject(HttpClient);

  list(): Observable<Expense[]> {
    return this.http.get<Expense[]>(API);
  }

  add(expense: ExpenseRequest): Observable<Expense> {
    return this.http.post<Expense>(API, expense);
  }

  remove(id: number): Observable<void> {
    return this.http.delete<void>(`${API}/${id}`);
  }

  summary(): Observable<Summary> {
    return this.http.get<Summary>(`${API}/summary`);
  }
}
