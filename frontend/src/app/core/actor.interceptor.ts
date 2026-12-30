import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { SessionService } from './session.service';

/** Adds the acting adjuster's name to write requests so the audit trail records who did what. */
export const actorInterceptor: HttpInterceptorFn = (req, next) => {
  if (req.method === 'GET') return next(req);
  const name = inject(SessionService).actorName;
  return next(req.clone({ setHeaders: { 'X-Actor': name } }));
};
