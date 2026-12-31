import { Routes } from '@angular/router';

export const CUSTOMER_ROUTES: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./customer-list/customer-list')
        .then(m => m.CustomerList)
  },
  {
    path: 'create',
    loadComponent: () =>
      import('./customer-create/customer-create')
        .then(m => m.CustomerCreate)
  },
  {
    path: 'inactive',
    loadComponent: () =>
      import('./customer-inactive-list/customer-inactive-list')
        .then(m => m.CustomerInactiveList)
  },
  {
    path: ':id/edit',
    loadComponent: () =>
      import('./customer-edit/customer-edit')
        .then(m => m.CustomerEdit)
  }
];


