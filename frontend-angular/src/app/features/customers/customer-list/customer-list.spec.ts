import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { CustomerList } from './customer-list';
import { Customer } from '../models/customer.model';

const customer: Customer = {
  id: 7,
  firstName: 'Paul',
  lastName: 'Grant',
  email: 'paul@example.com',
  phoneNumber: '555-0100',
  isActive: true,
  createdAt: '2026-01-02T09:30:00Z'
};

describe('CustomerList', () => {
  afterEach(() => vi.restoreAllMocks());

  it('shows the loaded customers without writing them to the console', async () => {
    const logSpy = vi.spyOn(console, 'log').mockImplementation(() => undefined);

    await TestBed.configureTestingModule({
      imports: [CustomerList],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    const fixture = TestBed.createComponent(CustomerList);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController)
      .expectOne('https://localhost:7066/api/Customers')
      .flush([customer]);
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('paul@example.com');
    expect(logSpy).not.toHaveBeenCalled();
  });
});
