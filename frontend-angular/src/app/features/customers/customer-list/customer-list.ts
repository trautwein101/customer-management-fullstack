import { Component, inject, OnInit, signal, computed, effect } from '@angular/core';
import { catchError, finalize, of, tap, map, debounceTime, distinctUntilChanged, switchMap, 
  startWith, Subject, merge, withLatestFrom } from 'rxjs';
import { RouterLink } from '@angular/router';

import { CustomerService } from '../services/customer';
import { Customer } from '../models/customer.model';

//import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { form, FormField } from '@angular/forms/signals';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';

@Component({
  selector: 'app-customer-list',
  //imports: [RouterLink, ReactiveFormsModule],
  imports: [RouterLink, FormField],
  templateUrl: './customer-list.html',
  styleUrl: './customer-list.scss',   
})
//export class CustomerList implements OnInit {
export class CustomerList {

  private readonly customerService = inject(CustomerService);
  private readonly refresh$ = new Subject<void>();

  customers = signal<Customer[]>([]);
  isLoading = signal(false);
  errorMessage = signal('');

  totalCustomers = computed(() => this.customers().length);
  activeCustomers = computed(() => this.customers().filter(c => c.isActive).length);
  inactiveCustomers = computed(() => this.customers().filter(c => !c.isActive).length);

  // searchControl = new FormControl('', {
  //   nonNullable: true
  // });

  searchModel = signal({
    term: ''
  });

  searchForm = form(this.searchModel);

  constructor() {

    effect(() => {
      console.log('Customer satisfaction changed:');
      console.log('Total:', this.totalCustomers());
      console.log('Active:', this.activeCustomers());
      console.log('Inactive:', this.inactiveCustomers());
    });

    // const search$ = this.searchControl.valueChanges.pipe(
    //     map(term => term.trim()),
    //     debounceTime(300),
    //     startWith(this.searchControl.value.trim()),
    //     distinctUntilChanged()
    // );

    const search$ = toObservable(this.searchForm.term().value)
    .pipe(
      map(term => term.trim()),
      debounceTime(300),
      startWith(this.searchForm.term().value().trim()),
      distinctUntilChanged()
    );

    merge(
      search$,
      this.refresh$.pipe(
        withLatestFrom(search$),
        map(([, term]) => term)
      )
    )
      .pipe(
        // map(term => term.trim()),
        // debounceTime(300),
        // startWith(this.searchControl.value.trim()),
        // distinctUntilChanged(),
        switchMap(term => {
          this.isLoading.set(true);
          this.errorMessage.set('');

          const request$ = term === ''
            ? this.customerService.getCustomers()
            : this.customerService.searchCustomers(term);

            return request$.pipe(
              catchError(error => {
                console.error('Error searching customers:', error);
                this.errorMessage.set('Unable to search customers.');

                return of([] as Customer[]);
              }),
              
              finalize(() => this.isLoading.set(false))
            );
        }),
        takeUntilDestroyed()
      )
      .subscribe(data => {
        this.customers.set(data);
      });
  }

  //ngOnInit(): void {
    //this.loadCustomers();
  //}

  // loadCustomers() : void {
  //   this.isLoading.set(true);
  //   this.errorMessage.set('');

  //   this.customerService.getCustomers()
  //     .pipe(
  //         tap((data) => {
  //           console.log('API returned customers:', data);
  //           console.log('Number of customers:', data.length);
  //         }), 
  //         map((data) => {
  //           return data.map(customer => ({
  //             ...customer,
  //             firstName: customer.firstName.toUpperCase()
  //           }))
  //         }),
  //         tap((data) => {
  //           console.log('After map:', data);
  //         }),
  //       catchError((error) => {
  //         console.error('Error loading customers:', error);
  //         this.errorMessage.set('Unable to load customers.');

  //         return of([] as Customer[]);
  //       }),
  //       finalize(() => this.isLoading.set(false))
  //     )
  //     .subscribe({
  //       next: (data) => {
  //         this.customers.set(data);
  //       },
  //       error: (error) => {
  //         console.error('Error loading customers:', error);
  //         this.errorMessage.set('Unable to load customers');
  //       }
  //     });
  // }

  deleteCustomer(id: number): void {
    if(!confirm('Are you sure you want to delete this customer?')){
      return;
    }

    this.customerService.deleteCustomer(id)
    .subscribe({
      next: () => {
        this.refresh$.next();
      },
      error: (error) => {
        console.error('Error deleting customer:', error);
        this.errorMessage.set('Unable to delete customer.');
      }
    });

  }

}
