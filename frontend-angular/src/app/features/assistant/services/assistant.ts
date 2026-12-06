import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

import { environment } from '../../../../environments/environment';
import { AskAssistantRequest, AskAssistantResponse } from '../models/assistant.model';

@Injectable({
  providedIn: 'root'
})
export class AssistantService {
  private readonly http = inject(HttpClient);

  private readonly apiUrl = `${environment.apiBaseUrl}/assistant/ask`;

  /** Sends one stand-alone question. The auth interceptor adds the token. */
  ask(question: string): Observable<AskAssistantResponse> {
    const request: AskAssistantRequest = { question };
    return this.http.post<AskAssistantResponse>(this.apiUrl, request);
  }
}
