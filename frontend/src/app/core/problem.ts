import { HttpErrorResponse } from '@angular/common/http';

export interface ApiProblem {
  status: number;
  message: string;
  /** True when the claim changed under the user (HTTP 409) and should be reloaded. */
  stale: boolean;
}

/** Turns any HTTP failure into something safe to show: the API's RFC 7807 `detail`, or a friendly fallback. */
export function toProblem(err: unknown): ApiProblem {
  if (err instanceof HttpErrorResponse) {
    if (err.status === 0) {
      return { status: 0, stale: false, message: 'Cannot reach the server. Check that the API is running and try again.' };
    }
    const detail = typeof err.error?.detail === 'string' ? err.error.detail : null;
    return {
      status: err.status,
      stale: err.status === 409,
      message: detail ?? `The request failed (${err.status}). Please try again.`,
    };
  }
  return { status: -1, stale: false, message: 'Something unexpected went wrong.' };
}
