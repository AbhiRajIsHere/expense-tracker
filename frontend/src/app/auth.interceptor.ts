import { HttpInterceptorFn } from '@angular/common/http';

/**
 * Attaches the stored JWT as a Bearer token on every outgoing request.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const token = localStorage.getItem('et_token');
  if (token) {
    req = req.clone({
      setHeaders: { Authorization: `Bearer ${token}` },
    });
  }
  return next(req);
};
