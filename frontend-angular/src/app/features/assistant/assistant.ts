import { Component, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, RouterLink } from '@angular/router';
import { form, FormField, maxLength, required } from '@angular/forms/signals';
import { finalize } from 'rxjs';

import { AuthService } from '../../core/auth/services/auth.service';
import { AssistantService } from './services/assistant';
import { AssistantExchange } from './models/assistant.model';

/** data-model.md AskAssistantRequestDto.Question */
export const MAX_QUESTION_LENGTH = 500;

@Component({
  selector: 'app-assistant',
  imports: [FormField, RouterLink],
  templateUrl: './assistant.html',
  styleUrl: './assistant.scss'
})
export class Assistant {
  private readonly assistantService = inject(AssistantService);
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);

  readonly maxQuestionLength = MAX_QUESTION_LENGTH;

  isLoading = signal(false);
  errorMessage = signal('');

  /** Display only (newest first). Never sent back to the server: each question stands alone (FR-005). */
  exchanges = signal<AssistantExchange[]>([]);

  questionModel = signal({ question: '' });

  questionForm = form(this.questionModel, (path) => {
    required(path.question);
    maxLength(path.question, MAX_QUESTION_LENGTH);
  });

  questionLength = computed(() => this.questionModel().question.length);

  /** Also rejects whitespace-only questions, matching the API's rule (FR-004). */
  canSubmit = computed(() =>
    !this.isLoading() &&
    this.questionForm().valid() &&
    this.questionModel().question.trim().length > 0
  );

  ask(): void {
    const question = this.questionModel().question.trim();

    if (!this.canSubmit()) {
      this.questionForm.question().markAsTouched();
      return;
    }

    this.isLoading.set(true);
    this.errorMessage.set('');

    this.assistantService.ask(question)
      .pipe(finalize(() => this.isLoading.set(false)))
      .subscribe({
        next: (response) => {
          this.exchanges.update(list => [
            { question, answer: response.answer, outcome: response.outcome },
            ...list
          ]);
          this.questionModel.set({ question: '' });
        },
        error: (error: HttpErrorResponse) => this.handleError(error)
      });
  }

  /** research.md R10: map HTTP errors to friendly messages; no technical details. */
  private handleError(error: HttpErrorResponse): void {
    switch (error.status) {
      case 400:
        this.errorMessage.set(
          `Please enter a question of 1 to ${MAX_QUESTION_LENGTH} characters.`);
        break;
      case 401:
        // Session expired (FR-002): sign out and go to the login page.
        this.authService.logout();
        this.router.navigate(['/login']);
        break;
      case 429:
        this.errorMessage.set(
          'You have asked a lot of questions in a short time. Please wait a moment and try again.');
        break;
      default:
        // 503, network errors (status 0) and anything unexpected.
        this.errorMessage.set(
          'The assistant is temporarily unavailable. Please try again later.');
        break;
    }
  }
}
