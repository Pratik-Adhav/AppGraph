import { HttpInterceptorFn } from '@angular/common/http';

// Rewrites legacy URLs: requests may reach a different URL than the one in the calling code.
export const apiVersionInterceptor: HttpInterceptorFn = (req, next) =>
  next(req.url.includes('/v1/') ? req.clone({ url: req.url.replace('/v1/', '/') }) : req);
