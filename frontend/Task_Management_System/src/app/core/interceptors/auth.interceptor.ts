import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService } from '../services/auth.service';

/** Adds the JWT to API calls. When it has expired, refreshes it once and repeats the call. */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);

  // The auth endpoints work without a token, and a 401 from them must not start a refresh
  if (!req.url.startsWith(`${environment.apiUrl}/`) || req.url.startsWith(`${environment.apiUrl}/auth/`)) {
    return next(req);
  }

  return next(withToken(req, auth.getAccessToken())).pipe(
    catchError((err: HttpErrorResponse) => {
      if (err.status !== 401 || !auth.isLoggedIn()) return throwError(() => err);
      return auth.refreshToken().pipe(
        switchMap(session => next(withToken(req, session.accessToken)))
      );
    })
  );
};

function withToken(req: HttpRequest<unknown>, token: string | null): HttpRequest<unknown> {
  return token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;
}
