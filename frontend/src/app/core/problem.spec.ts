import { HttpErrorResponse } from '@angular/common/http';
import { toProblem } from './problem';

describe('toProblem', () => {
  it('uses the API detail text', () => {
    const p = toProblem(new HttpErrorResponse({ status: 422, error: { detail: 'A reason is required.' } }));
    expect(p).toEqual({ status: 422, stale: false, message: 'A reason is required.' });
  });

  it('flags 409 as stale data', () => {
    const p = toProblem(new HttpErrorResponse({ status: 409, error: { detail: 'Changed by someone else.' } }));
    expect(p.stale).toBe(true);
  });

  it('explains a network failure', () => {
    const p = toProblem(new HttpErrorResponse({ status: 0 }));
    expect(p.message).toContain('Cannot reach the server');
  });

  it('falls back when the body has no detail', () => {
    const p = toProblem(new HttpErrorResponse({ status: 500, error: 'boom' }));
    expect(p.message).toContain('500');
  });
});
