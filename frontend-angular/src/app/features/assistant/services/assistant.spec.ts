import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { AssistantService } from './assistant';
import { AskAssistantResponse } from '../models/assistant.model';

describe('AssistantService', () => {
  let service: AssistantService;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });

    service = TestBed.inject(AssistantService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpTesting.verify(); // no unexpected requests
  });

  it('POSTs the question to /api/assistant/ask and returns the response', () => {
    let received: AskAssistantResponse | undefined;

    service.ask('How many active customers do we have?').subscribe(r => (received = r));

    const req = httpTesting.expectOne('https://localhost:7066/api/assistant/ask');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ question: 'How many active customers do we have?' });

    req.flush({ answer: 'There are 12 active customers.', outcome: 'Answered' });

    expect(received).toEqual({ answer: 'There are 12 active customers.', outcome: 'Answered' });
  });
});
