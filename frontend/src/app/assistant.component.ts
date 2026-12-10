import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { AiService } from './ai.service';
import { AiStatus, AskResponse, UserDocument } from './models';

/**
 * "Ask my expenses": upload receipts / bank statements (PDF) and ask questions.
 * Answers come from the RAG endpoint and list the sources they were based on.
 */
@Component({
  selector: 'app-assistant',
  imports: [FormsModule, DatePipe],
  templateUrl: './assistant.component.html',
  styleUrls: ['./app.component.css', './assistant.component.css'],
})
export class AssistantComponent {
  private ai = inject(AiService);

  status = signal<AiStatus | null>(null);
  documents = signal<UserDocument[]>([]);
  uploading = signal(false);
  asking = signal(false);
  result = signal<AskResponse | null>(null);
  error = signal<string | null>(null);
  question = '';

  readonly examples = [
    'How much did I spend on food this month?',
    'What was the total on my pharmacy receipt?',
  ];

  constructor() {
    this.ai.status().subscribe((s) => this.status.set(s));
    this.loadDocuments();
  }

  onFile(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = ''; // allow choosing the same file again
    if (!file) return;

    this.error.set(null);
    this.uploading.set(true);
    this.ai
      .upload(file)
      .pipe(finalize(() => this.uploading.set(false)))
      .subscribe({
        next: () => this.loadDocuments(),
        error: (err) => this.error.set(this.message(err, 'Upload failed.')),
      });
  }

  removeDocument(id: number): void {
    this.ai.removeDocument(id).subscribe(() => this.loadDocuments());
  }

  ask(question = this.question): void {
    const q = question.trim();
    if (!q || this.asking()) return;
    this.question = q;
    this.error.set(null);
    this.asking.set(true);
    this.ai
      .ask(q)
      .pipe(finalize(() => this.asking.set(false)))
      .subscribe({
        next: (r) => this.result.set(r),
        error: (err) => this.error.set(this.message(err, 'Could not get an answer.')),
      });
  }

  private loadDocuments(): void {
    this.ai.documents().subscribe((d) => this.documents.set(d));
  }

  private message(err: any, fallback: string): string {
    return typeof err?.error === 'string' ? err.error : fallback;
  }
}
