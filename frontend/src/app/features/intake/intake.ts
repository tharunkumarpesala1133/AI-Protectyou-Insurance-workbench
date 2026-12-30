import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule, NgForm } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatNativeDateModule } from '@angular/material/core';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { forkJoin } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { dateOnlyAsUtcTimestamp, localDateOnly } from '../../core/date-input';
import { ClaimDetail, ClaimSummary, Policy } from '../../core/models';
import { toProblem } from '../../core/problem';

@Component({
  selector: 'app-intake-dashboard',
  imports: [
    CurrencyPipe, DatePipe, FormsModule, MatButtonModule, MatDatepickerModule, MatFormFieldModule, MatIconModule,
    MatInputModule, MatNativeDateModule, MatProgressBarModule, MatSelectModule,
  ],
  templateUrl: './intake.html',
  styleUrl: './intake.scss',
})
export class IntakeDashboard {
  private readonly api = inject(ApiService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly policies = signal<Policy[]>([]);
  protected readonly recent = signal<ClaimSummary[]>([]);
  protected readonly receipt = signal<ClaimDetail | null>(null);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected claimantName = '';
  protected claimantEmail = '';
  protected claimantPhone = '';
  protected policyId: number | null = null;
  protected readonly maxLossDate = localDateOnly();
  protected lossDate: Date | null = localDateOnly();
  protected description = '';

  constructor() {
    this.load();
  }

  protected submit(form: NgForm): void {
    if (form.invalid || this.policyId === null || this.lossDate === null) {
      form.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.error.set(null);
    this.receipt.set(null);
    this.api.createFnol({
      policyId: this.policyId,
      claimantName: this.claimantName,
      claimantEmail: this.claimantEmail,
      claimantPhone: this.claimantPhone,
      lossDate: dateOnlyAsUtcTimestamp(this.lossDate),
      description: this.description,
    }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (claim) => {
        this.receipt.set(claim);
        this.saving.set(false);
        this.resetForm(form);
        this.loadRecent();
      },
      error: (err) => {
        this.error.set(toProblem(err).message);
        this.saving.set(false);
      },
    });
  }

  private load(): void {
    forkJoin({
      policies: this.api.intakePolicies(),
      claims: this.api.claims({ status: 'New', sort: 'newest', page: 1, pageSize: 8 }),
    }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: ({ policies, claims }) => {
        this.policies.set(policies);
        this.recent.set(claims.items);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(toProblem(err).message);
        this.loading.set(false);
      },
    });
  }

  private loadRecent(): void {
    this.api.claims({ status: 'New', sort: 'newest', page: 1, pageSize: 8 })
      .pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
        next: (claims) => this.recent.set(claims.items),
        error: (err) => this.error.set(toProblem(err).message),
      });
  }

  private resetForm(form: NgForm): void {
    this.claimantName = '';
    this.claimantEmail = '';
    this.claimantPhone = '';
    this.policyId = null;
    this.lossDate = localDateOnly();
    this.description = '';
    form.resetForm({
      claimantName: this.claimantName,
      claimantEmail: this.claimantEmail,
      claimantPhone: this.claimantPhone,
      policyId: this.policyId,
      lossDate: this.lossDate,
      description: this.description,
    });
  }
}
