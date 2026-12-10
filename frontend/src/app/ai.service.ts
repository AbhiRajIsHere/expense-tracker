import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AiStatus, AskResponse, CategorizeResponse, UserDocument } from './models';

const API = 'http://localhost:5080/api/ai';

/** Calls the AI endpoints: categorization, document upload (RAG ingestion) and Q&A. */
@Injectable({ providedIn: 'root' })
export class AiService {
  private http = inject(HttpClient);

  status(): Observable<AiStatus> {
    return this.http.get<AiStatus>(`${API}/status`);
  }

  categorize(title: string): Observable<CategorizeResponse> {
    return this.http.post<CategorizeResponse>(`${API}/categorize`, { title });
  }

  documents(): Observable<UserDocument[]> {
    return this.http.get<UserDocument[]>(`${API}/documents`);
  }

  upload(file: File): Observable<UserDocument> {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http.post<UserDocument>(`${API}/documents`, form);
  }

  removeDocument(id: number): Observable<void> {
    return this.http.delete<void>(`${API}/documents/${id}`);
  }

  ask(question: string): Observable<AskResponse> {
    return this.http.post<AskResponse>(`${API}/ask`, { question });
  }
}
