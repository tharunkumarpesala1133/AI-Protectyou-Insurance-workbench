import { InjectionToken } from '@angular/core';

/** Base URL of the Claims API. Override in tests or when the backend runs elsewhere. */
export const API_BASE = new InjectionToken<string>('API_BASE', {
  providedIn: 'root',
  factory: () => 'http://localhost:5276/api',
});
