import { inject } from "@angular/core";
import { HttpInterceptorFn} from '@angular/common/http';
import { Router } from "@angular/router";
import { catchError, throwError } from "rxjs";

import { AuthService } from "../services/auth.service";

export const authInterceptor: HttpInterceptorFn = (req,next) => {

    const authService = inject(AuthService);
    const router = inject(Router);

    const token = authService.getToken();

    const isApiRequest =  req.url.startsWith('https://localhost:7066/api/');

    const isLoginRequest = req.url === 'https://localhost:7066/api/Auth/login';

    if(!isApiRequest || isLoginRequest){
        return next(req);
    }

    const authRequest =  token ? req.clone({
        setHeaders: {
             Authorization: `Bearer ${token}`
        }
    })
    : req;

    return next(authRequest).pipe(
      catchError(error => {

        if(error.status === 401){
            authService.logout();
            router.navigate(['/login']);
        }

        return throwError(() => error);

      })  
    );
};

