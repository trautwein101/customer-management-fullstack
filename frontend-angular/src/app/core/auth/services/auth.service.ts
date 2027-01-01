import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, finalize } from 'rxjs';
import { LoginRequest, LoginResponse } from '../models/auth.model';

@Injectable({
    providedIn: 'root'
})
export class AuthService {

    private readonly http = inject(HttpClient);

    private readonly apiUrl =
        'https://localhost:7066/api/Auth';

    login(credentials: LoginRequest): Observable<LoginResponse> {
        return this.http.post<LoginResponse>(
            `${this.apiUrl}/login`,
            credentials,
            {
                withCredentials: true,
                headers: {
                    'X-CSRF-Protection': '1'
                }
            }
        );
    }

    refresh(): Observable<LoginResponse> {
        return this.http.post<LoginResponse>(
            `${this.apiUrl}/refresh`,
            null,
            {
                withCredentials: true,
                headers: {
                    'X-CSRF-Protection': '1'
                }
            }
        );
    }

    saveToken(token: string): void {
        sessionStorage.setItem('authToken', token);
    }

    getToken(): string | null {
        return sessionStorage.getItem('authToken');
    }

    clearToken(): void {
        sessionStorage.removeItem('authToken');
    }

    isAuthenticated(): boolean {
        const token = this.getToken();

        if (!token) {
            return false;
        }

        try {
            const base64 = token.split('.')[1]
                .replace(/-/g, '+')
                .replace(/_/g, '/');

            const payload = JSON.parse(atob(base64));

            const currentTime =
                Math.floor(Date.now() / 1000);

            return typeof payload.exp === 'number' &&
                payload.exp > currentTime;

        } catch {
            return false;
        }
    }

    logout(): Observable<void> {
        return this.http.post<void>(
            `${this.apiUrl}/logout`,
            null,
            {
                withCredentials: true,
                headers: {
                    'X-CSRF-Protection': '1'
                }
            }
        ).pipe(
            finalize(() => {
                this.clearToken();
            })
        );
    }
}