import { Injectable, computed, inject, signal } from '@angular/core';
import { ApiService } from './api.service';
import { Adjuster } from './models';

const KEY = 'cw.demoUser';
const LEGACY_ADJUSTER_KEY = 'cw.adjusterId';
const INTAKE_USER: DemoUser = { key: 'intake', name: 'FNOL Intake Desk', role: 'intake', adjusterId: null };

export interface DemoUser {
  key: string;
  name: string;
  role: 'intake' | 'adjuster';
  adjusterId: number | null;
}

/** Demo identity only; it is not authentication or authorization. */
@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly api = inject(ApiService);

  readonly adjusters = signal<Adjuster[]>([]);
  readonly users = computed<DemoUser[]>(() => [
    INTAKE_USER,
    ...this.adjusters().map((adjuster) => ({
      key: `adjuster:${adjuster.id}`,
      name: adjuster.name,
      role: 'adjuster' as const,
      adjusterId: adjuster.id,
    })),
  ]);
  readonly selectedUserKey = signal(readStored());
  readonly user = computed(() => this.users().find((user) => user.key === this.selectedUserKey()) ?? INTAKE_USER);
  readonly role = computed(() => this.user().role);
  readonly adjusterId = computed(() => this.user().adjusterId);
  readonly loadError = signal<string | null>(null);

  load(): void {
    this.api.adjusters().subscribe({
      next: (list) => {
        this.adjusters.set(list);
        if (!this.users().some((user) => user.key === this.selectedUserKey())) this.select(INTAKE_USER.key);
      },
      error: () => this.loadError.set('Could not load demo users. Is the API running on port 5276?'),
    });
  }

  select(userKey: string): void {
    if (!this.users().some((user) => user.key === userKey)) return;
    this.selectedUserKey.set(userKey);
    localStorage.setItem(KEY, userKey);
  }

  get actorName(): string {
    return this.user().name;
  }
}

function readStored(): string {
  const stored = localStorage.getItem(KEY);
  if (stored) return stored;
  const legacyAdjusterId = Number(localStorage.getItem(LEGACY_ADJUSTER_KEY));
  return Number.isInteger(legacyAdjusterId) && legacyAdjusterId > 0
    ? `adjuster:${legacyAdjusterId}`
    : INTAKE_USER.key;
}
