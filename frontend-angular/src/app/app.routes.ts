import { Routes } from '@angular/router';
import { Login } from './features/auth/login/login';
import { authGuard } from './core/auth/guards/auth.guard';

export const routes: Routes = [
    {
        path: '',
        redirectTo: 'login',
        pathMatch: 'full'
    },
    {
        path: 'login',
        component: Login
    },
    {
        path: 'customers',
        loadChildren: () => 
            import('./features/customers/customers.routes')
                .then(m => m.CUSTOMER_ROUTES),
        canActivate: [authGuard]
    },
    {
        path: 'assistant',
        loadComponent: () =>
             import('./features/assistant/assistant')
                .then(m => m.Assistant),
        canActivate: [authGuard]
    }
];
