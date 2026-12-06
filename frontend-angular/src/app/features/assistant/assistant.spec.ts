import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { Assistant } from './assistant';
import { AuthService } from '../../core/auth/services/auth.service';

const ASK_URL = 'https://localhost:7066/api/assistant/ask';

describe('Assistant', () => {
  let component: Assistant;
  let httpTesting: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [Assistant],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    component = TestBed.createComponent(Assistant).componentInstance;
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  function typeQuestion(question: string): void {
    component.questionModel.set({ question });
  }

  // ---------- T053: validation, loading and answers ----------

  it('blocks an empty question', () => {
    typeQuestion('');
    component.ask();

    httpTesting.expectNone(ASK_URL);
    expect(component.canSubmit()).toBe(false);
  });

  it('blocks a whitespace-only question', () => {
    typeQuestion('   ');
    component.ask();

    httpTesting.expectNone(ASK_URL);
  });

  it('blocks a question longer than 500 characters', () => {
    typeQuestion('a'.repeat(501));
    component.ask();

    httpTesting.expectNone(ASK_URL);
    expect(component.canSubmit()).toBe(false);
  });

  it('shows the loading state while a request is in flight', () => {
    typeQuestion('How many active customers do we have?');
    component.ask();

    expect(component.isLoading()).toBe(true);
    expect(component.canSubmit()).toBe(false); // no double submit (FR-007)

    httpTesting.expectOne(ASK_URL).flush({ answer: 'There are 12 active customers.', outcome: 'Answered' });

    expect(component.isLoading()).toBe(false);
  });

  it('adds the answer to the exchanges and clears the question', () => {
    typeQuestion('How many active customers do we have?');
    component.ask();

    const req = httpTesting.expectOne(ASK_URL);
    expect(req.request.body).toEqual({ question: 'How many active customers do we have?' });
    req.flush({ answer: 'There are 12 active customers.', outcome: 'Answered' });

    expect(component.exchanges()).toEqual([
      { question: 'How many active customers do we have?', answer: 'There are 12 active customers.', outcome: 'Answered' }
    ]);
    expect(component.questionModel().question).toBe('');
  });

  // ---------- T054: error mapping ----------

  it('signs out and goes to the login page on 401', () => {
    const authService = TestBed.inject(AuthService);
    const router = TestBed.inject(Router);
    const logout = vi.spyOn(authService, 'logout');
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    typeQuestion('How many active customers do we have?');
    component.ask();
    httpTesting.expectOne(ASK_URL).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(logout).toHaveBeenCalled();
    expect(navigate).toHaveBeenCalledWith(['/login']);
  });

  it('asks the user to wait on 429', () => {
    typeQuestion('How many active customers do we have?');
    component.ask();
    httpTesting.expectOne(ASK_URL).flush(null, { status: 429, statusText: 'Too Many Requests' });

    expect(component.errorMessage()).toContain('Please wait');
    expect(component.isLoading()).toBe(false);
  });

  it('says temporarily unavailable on 503', () => {
    typeQuestion('#simulate-error');
    component.ask();
    httpTesting.expectOne(ASK_URL).flush(null, { status: 503, statusText: 'Service Unavailable' });

    expect(component.errorMessage()).toContain('temporarily unavailable');
  });

  it('says temporarily unavailable on a network error (status 0)', () => {
    typeQuestion('How many active customers do we have?');
    component.ask();
    httpTesting.expectOne(ASK_URL).error(new ProgressEvent('error'), { status: 0 });

    expect(component.errorMessage()).toContain('temporarily unavailable');
  });
});
