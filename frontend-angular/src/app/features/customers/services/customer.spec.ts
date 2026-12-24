import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { CustomerService } from './customer';

describe('CustomerService', () => {
  let service: CustomerService;
  let httpTesting: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });

    service = TestBed.inject(CustomerService);
    httpTesting = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpTesting.verify());

  it('GETs inactive customers from /api/Customers/inactive', () => {
    service.getInactiveCustomers().subscribe();

    const req = httpTesting.expectOne('https://localhost:7066/api/Customers/inactive');
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('POSTs to /api/Customers/{id}/reactivate', () => {
    service.reactivateCustomer(7).subscribe();

    const req = httpTesting.expectOne('https://localhost:7066/api/Customers/7/reactivate');
    expect(req.request.method).toBe('POST');
    req.flush(null, { status: 204, statusText: 'No Content' });
  });
});
