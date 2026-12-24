import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { CustomerInactiveList } from './customer-inactive-list';
import { Customer } from '../models/customer.model';

const INACTIVE_URL = 'https://localhost:7066/api/Customers/inactive';
const REACTIVATE_URL = 'https://localhost:7066/api/Customers/7/reactivate';

const grant: Customer = {
  id: 7,
  firstName: 'Paul',
  lastName: 'Grant',
  email: 'paul@example.com',
  phoneNumber: '555-0100',
  isActive: false,
  createdAt: '2026-01-02T09:30:00Z'
};
const lopez: Customer = { ...grant, id: 3, firstName: 'Maria', lastName: 'Lopez', email: 'maria@example.com', phoneNumber: null };

describe('CustomerInactiveList', () => {
  let fixture: ComponentFixture<CustomerInactiveList>;
  let page: HTMLElement;
  let httpTesting: HttpTestingController;

  beforeEach(async () => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);

    await TestBed.configureTestingModule({
      imports: [CustomerInactiveList],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    fixture = TestBed.createComponent(CustomerInactiveList);
    page = fixture.nativeElement;
    httpTesting = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
  });

  afterEach(() => {
    httpTesting.verify();
    vi.restoreAllMocks();
  });

  function respondToLoad(customers: Customer[]): void {
    httpTesting.expectOne(INACTIVE_URL).flush(customers);
    fixture.detectChanges();
  }

  function rows(): string[][] {
    return Array.from(page.querySelectorAll('tbody tr')).map(row =>
      Array.from(row.querySelectorAll('td')).map(cell => cell.textContent!.trim()));
  }

  function buttons(): HTMLButtonElement[] {
    return Array.from(page.querySelectorAll('tbody button'));
  }

  function clickFirstReactivate(): void {
    buttons()[0].click();
    fixture.detectChanges();
  }

  it('shows a loading message until the customers arrive', () => {
    expect(page.textContent).toContain('Loading inactive customers...');
    expect(page.textContent).not.toContain('No inactive customers found.');

    respondToLoad([grant]);

    expect(page.textContent).not.toContain('Loading inactive customers...');
  });

  it('shows each inactive customer with a Reactivate button', () => {
    respondToLoad([grant, lopez]);

    expect(rows()).toEqual([
      ['Paul', 'Grant', 'paul@example.com', '555-0100', 'Reactivate'],
      ['Maria', 'Lopez', 'maria@example.com', '-', 'Reactivate']
    ]);
  });

  it('shows the empty message when there are no inactive customers', () => {
    respondToLoad([]);

    expect(page.textContent).toContain('No inactive customers found.');
  });

  it('shows an error instead of the empty message when loading fails', () => {
    httpTesting.expectOne(INACTIVE_URL).flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(page.textContent).toContain('Unable to load inactive customers.');
    expect(page.textContent).not.toContain('No inactive customers found.');
  });

  it('reactivates without a prompt, disables the buttons, then reloads the list', () => {
    const confirmSpy = vi.spyOn(window, 'confirm').mockReturnValue(false);
    respondToLoad([grant, lopez]);

    clickFirstReactivate();

    expect(confirmSpy).not.toHaveBeenCalled();
    expect(buttons().map(button => button.disabled)).toEqual([true, true]);

    httpTesting.expectOne(REACTIVATE_URL).flush(null, { status: 204, statusText: 'No Content' });
    respondToLoad([lopez]);

    expect(rows().map(row => row[1])).toEqual(['Lopez']);
    expect(buttons()[0].disabled).toBe(false);
  });

  it('keeps the list and allows a retry when reactivation fails', () => {
    respondToLoad([grant, lopez]);

    clickFirstReactivate();
    httpTesting.expectOne(REACTIVATE_URL).flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();

    expect(page.textContent).toContain('Unable to reactivate customer.');
    expect(rows()).toHaveLength(2);
    expect(buttons()[0].disabled).toBe(false);

    clickFirstReactivate();
    expect(page.textContent).not.toContain('Unable to reactivate customer.');
    httpTesting.expectOne(REACTIVATE_URL).flush(null, { status: 204, statusText: 'No Content' });
    respondToLoad([lopez]);
  });
});
