// Used by new code only (AI Customer Assistant); existing services keep their own URLs.
// IMPORTANT: must stay identical to the prefix hard-coded in
// core/auth/interceptors/auth.interceptor.ts, or the token isn't attached (401 + logout).
export const environment = {
  apiBaseUrl: 'https://localhost:7066/api'
};
