import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';

import { CustomerService } from '../services/customer';
import { Customer } from '../models/customer.model';

@Component({
  selector: 'app-customer-inactive-list',
  imports: [RouterLink],
  templateUrl: './customer-inactive-list.html',
  styleUrl: './customer-inactive-list.scss',
})
export class CustomerInactiveList implements OnInit {
  private readonly customerService = inject(CustomerService);

  customers = signal<Customer[]>([]);
  isLoading = signal(false);
  isReactivating = signal(false);

  // Two signals, because a failed load replaces the list but a failed reactivation keeps it.
  loadError = signal('');
  reactivateError = signal('');

  ngOnInit(): void {
    this.loadCustomers();
  }

  loadCustomers(): void {
    this.isLoading.set(true);
    this.loadError.set('');

    this.customerService.getInactiveCustomers()
      .pipe(finalize(() => this.isLoading.set(false)))
      .subscribe({
        next: (customers) => this.customers.set(customers),
        error: (error: HttpErrorResponse) => {
          console.error('Error loading inactive customers. Status:', error.status);
          this.loadError.set('Unable to load inactive customers.');
        }
      });
  }

  reactivateCustomer(id: number): void {
    this.isReactivating.set(true);
    this.reactivateError.set('');

    this.customerService.reactivateCustomer(id)
      .pipe(finalize(() => this.isReactivating.set(false)))
      .subscribe({
        next: () => this.loadCustomers(),
        error: (error: HttpErrorResponse) => {
          console.error('Error reactivating customer. Status:', error.status);
          this.reactivateError.set('Unable to reactivate customer.');
        }
      });
  }
}
