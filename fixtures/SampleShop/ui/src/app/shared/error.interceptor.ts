import { HttpInterceptorFn } from '@angular/common/http';
import { catchError, throwError } from 'rxjs';

// A functional interceptor: logs failed requests and rethrows.
export const errorInterceptor: HttpInterceptorFn = (req, next) =>
  next(req).pipe(
    catchError((error: unknown) => {
      console.error(`Request to ${req.url} failed`, error);
      return throwError(() => error);
    }),
  );
