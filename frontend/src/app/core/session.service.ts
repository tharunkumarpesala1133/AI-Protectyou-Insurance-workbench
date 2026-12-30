import { Injectable, inject, signal } from '@angular/core';
import { ApiService } from './api.service';
import { Adjuster } from './models';

const KEY = 'cw.adjusterId';

/** Who is using the workbench. There is no login yet, so the adjuster is picked from a list (see ADR-006). */
@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly api = inject(ApiService);

  readonly adjusters = signal<Adjuster[]>([]);
  readonly adjusterId = signal<number | null>(readStored());
  readonly loadError = signal<string | null>(null);

  load(): void {
    this.api.adjusters().subscribe({
      next: (list) => {
        this.adjusters.set(list);
        // Fall back to the first adjuster if nothing valid is stored.
        if (!list.some((a) => a.id === this.adjusterId())) this.select(list[0]?.id ?? null);
      },
      error: () => this.loadError.set('Could not load adjusters. Is the API running on port 5276?'),
    });
  }

  select(id: number | null): void {
    this.adjusterId.set(id);
    if (id === null) localStorage.removeItem(KEY);
    else localStorage.setItem(KEY, String(id));
  }

  get actorName(): string {
    return this.adjusters().find((a) => a.id === this.adjusterId())?.name ?? 'Adjuster';
  }
}

function readStored(): number | null {
  const v = Number(localStorage.getItem(KEY));
  return Number.isInteger(v) && v > 0 ? v : null;
}
