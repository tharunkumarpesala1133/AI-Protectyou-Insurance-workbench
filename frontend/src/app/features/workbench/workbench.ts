import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, DestroyRef, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Router } from '@angular/router';
import { Subject, catchError, debounceTime, forkJoin, of, switchMap, tap } from 'rxjs';
import { ApiService } from '../../core/api.service';
import {
  CLAIM_STATUSES, ClaimQuery, ClaimStatus, ClaimSummary, ClaimType, Priority, WorkbenchSummary,
} from '../../core/models';
import { toProblem } from '../../core/problem';
import { SessionService } from '../../core/session.service';
import { Chip } from '../../shared/status-chip';

@Component({
  selector: 'app-workbench',
  imports: [
    CurrencyPipe, DatePipe, DecimalPipe, FormsModule, MatButtonModule, MatButtonToggleModule, MatCheckboxModule,
    MatFormFieldModule, MatIconModule, MatInputModule, MatPaginatorModule, MatProgressBarModule, MatSelectModule,
    MatTableModule, MatTooltipModule, Chip,
  ],
  templateUrl: './workbench.html',
  styleUrl: './workbench.scss',
})
export class Workbench {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly session = inject(SessionService);

  protected readonly statuses = CLAIM_STATUSES;
  protected readonly columns = ['claim', 'claimant', 'type', 'status', 'priority', 'adjuster', 'outstanding', 'age', 'updated'];

  // ---- state (signals) ----
  protected readonly rows = signal<ClaimSummary[]>([]);
  protected readonly total = signal(0);
  protected readonly summary = signal<WorkbenchSummary | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly lastLoaded = signal<Date | null>(null);

  // ---- filters ----
  protected scope: 'mine' | 'all' = 'mine';
  protected status: ClaimStatus | '' = '';
  protected type: ClaimType | '' = '';
  protected priority: Priority | '' = '';
  protected overdue = false;
  protected search = '';
  protected sort = 'priority';
  protected page = 0;
  protected pageSize = 10;

  private readonly reload$ = new Subject<void>();
  private readonly searchInput$ = new Subject<string>();

  constructor() {
    // switchMap cancels an in-flight request when a newer one starts, so a slow old response
    // can never overwrite fresher data (stale-response protection).
    this.reload$
      .pipe(
        tap(() => { this.loading.set(true); this.error.set(null); }),
        switchMap(() =>
          forkJoin({ list: this.api.claims(this.query()), summary: this.api.summary(this.scopeAdjuster()) }).pipe(
            catchError((err) => { this.error.set(toProblem(err).message); return of(null); }),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((res) => {
        this.loading.set(false);
        if (!res) return;
        this.rows.set(res.list.items);
        this.total.set(res.list.total);
        this.summary.set(res.summary);
        this.lastLoaded.set(new Date());
      });

    this.searchInput$.pipe(debounceTime(300), takeUntilDestroyed(this.destroyRef)).subscribe((v) => {
      this.search = v; this.page = 0; this.reload$.next();
    });

    // Reload when the acting adjuster changes (including the first time the session resolves).
    effect(() => {
      this.session.adjusterId();
      untracked(() => { this.page = 0; this.reload$.next(); });
    });
  }

  private scopeAdjuster(): number | null { return this.scope === 'mine' ? this.session.adjusterId() : null; }

  private query(): ClaimQuery {
    return {
      status: this.status, type: this.type, priority: this.priority, overdue: this.overdue, q: this.search,
      sort: this.sort, adjusterId: this.scopeAdjuster(), page: this.page + 1, pageSize: this.pageSize,
    };
  }

  protected filtersChanged(): void { this.page = 0; this.reload$.next(); }
  protected refresh(): void { this.reload$.next(); }
  protected onSearch(v: string): void { this.searchInput$.next(v); }
  protected onPage(e: PageEvent): void { this.page = e.pageIndex; this.pageSize = e.pageSize; this.reload$.next(); }
  protected open(c: ClaimSummary): void { this.router.navigate(['/claims', c.id]); }

  protected filterStatus(s: ClaimStatus): void { this.status = this.status === s ? '' : s; this.filtersChanged(); }
  protected showOverdue(): void { this.overdue = !this.overdue; this.filtersChanged(); }
  protected statusLabel(status: ClaimStatus): string {
    return status === 'WaitingForInformation' ? 'Waiting for Information' : status;
  }

  protected countFor(s: ClaimStatus): number { return this.summary()?.byStatus.find((x) => x.status === s)?.count ?? 0; }
  protected get hasFilters(): boolean { return !!(this.status || this.type || this.priority || this.overdue || this.search); }

  protected clearFilters(): void {
    this.status = ''; this.type = ''; this.priority = ''; this.overdue = false; this.search = '';
    this.filtersChanged();
  }
}
