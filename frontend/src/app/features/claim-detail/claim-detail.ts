import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, DestroyRef, effect, inject, input, signal, untracked } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { ApiService } from '../../core/api.service';
import { ClaimDetail, ClaimStatus, Repairer } from '../../core/models';
import { toProblem } from '../../core/problem';
import { SessionService } from '../../core/session.service';
import { PromptDialog, PromptData, PromptResult } from '../../shared/prompt-dialog';
import { Chip } from '../../shared/status-chip';

const POLL_MS = 5000;

@Component({
  selector: 'app-claim-detail',
  imports: [
    CurrencyPipe, DatePipe, DecimalPipe, FormsModule, RouterLink, MatButtonModule, MatFormFieldModule, MatIconModule,
    MatInputModule, MatProgressBarModule, MatSelectModule, MatTooltipModule, Chip,
  ],
  templateUrl: './claim-detail.html',
  styleUrl: './claim-detail.scss',
})
export class ClaimDetailPage {
  /** Route param, bound by withComponentInputBinding(). */
  readonly id = input.required<string>();

  private readonly api = inject(ApiService);
  private readonly dialog = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);
  protected readonly session = inject(SessionService);

  protected readonly claim = signal<ClaimDetail | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);
  protected readonly busy = signal(false);
  protected readonly repairers = signal<Repairer[]>([]);

  protected readonly categories = ['Photo', 'Estimate', 'Invoice', 'PoliceReport', 'Correspondence', 'Other'];
  protected docCategory = 'Photo';
  protected commentText = '';
  protected messageRepairerId: number | null = null;
  protected messageBody = '';

  constructor() {
    this.api.repairers().subscribe({ next: (r) => this.repairers.set(r) });

    effect(() => {
      const id = Number(this.id());
      untracked(() => this.load(id));
    });

    // Repairer messages are delivered asynchronously, so while any is pending we quietly re-poll.
    const timer = setInterval(() => {
      if (this.claim()?.messages.some((m) => m.status === 'Pending') && !this.busy()) this.load(Number(this.id()), true);
    }, POLL_MS);
    inject(DestroyRef).onDestroy(() => clearInterval(timer));
  }

  protected load(id = Number(this.id()), silent = false): void {
    if (!silent) { this.loading.set(true); this.loadError.set(null); }
    this.api.claim(id).subscribe({
      next: (c) => {
        // Ignore a response for a claim the user has already navigated away from.
        if (c.summary.id !== Number(this.id())) return;
        this.claim.set(c);
        this.loading.set(false);
        this.messageRepairerId ??= c.repairer?.id ?? null;
      },
      error: (err) => { if (!silent) { this.loading.set(false); this.loadError.set(toProblem(err).message); } },
    });
  }

  // ---- actions ----

  protected changeStatus(to: ClaimStatus): void {
    const c = this.claim()!;
    const needsReason = to === 'Rejected' || to === 'Investigating' && ['Closed', 'Rejected'].includes(c.summary.status);
    const confirmOnly = !needsReason;
    this.ask({
      title: `Move to ${to}`,
      message: confirmOnly ? `Change status from ${c.summary.status} to ${to}?` : undefined,
      textLabel: 'Reason', textRequired: needsReason, confirmLabel: `Move to ${to}`,
    }).then((r) => r && this.run(this.api.changeStatus(c.summary.id, to, c.summary.version, r.text), `Status is now ${to}`));
  }

  protected editReserve(): void {
    const c = this.claim()!;
    this.ask({
      title: 'Update reserve', message: `Policy limit ${c.policy.coverageLimit.toLocaleString()}. Paid so far ${c.summary.paid.toLocaleString()}.`,
      amountLabel: 'New reserve', amountInitial: c.summary.reserve || undefined,
      textLabel: 'Reason', textRequired: true, confirmLabel: 'Save reserve',
    }).then((r) => r && this.run(this.api.setReserve(c.summary.id, r.amount!, c.summary.version, r.text!), 'Reserve updated'));
  }

  protected recordPayment(): void {
    const c = this.claim()!;
    this.ask({
      title: 'Record payment', message: `Outstanding reserve: ${c.summary.outstanding.toLocaleString()}.`,
      amountLabel: 'Payment amount', textLabel: 'Note', confirmLabel: 'Record payment',
    }).then((r) => r && this.run(this.api.recordPayment(c.summary.id, r.amount!, c.summary.version, r.text), 'Payment recorded'));
  }

  protected reassign(adjusterId: number): void {
    const c = this.claim()!;
    this.run(this.api.assign(c.summary.id, adjusterId, c.summary.version), 'Claim reassigned');
  }

  protected addComment(): void {
    const c = this.claim()!;
    const comment = this.commentText.trim();
    if (!comment) return;
    this.run(this.api.addComment(c.summary.id, comment, c.summary.version), 'Internal comment added',
      () => (this.commentText = ''));
  }

  protected send(): void {
    const c = this.claim()!;
    if (!this.messageRepairerId || !this.messageBody.trim()) return;
    this.run(this.api.sendMessage(c.summary.id, this.messageRepairerId, this.messageBody), 'Message queued for delivery',
      () => (this.messageBody = ''));
  }

  protected upload(input: HTMLInputElement): void {
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;
    if (file.size > 10 * 1024 * 1024) { this.snack.open('That file is over the 10 MB limit.', 'OK', { duration: 5000 }); return; }
    this.run(this.api.uploadDocument(this.claim()!.summary.id, file, this.docCategory), `Attached ${file.name}`);
  }

  protected docUrl(docId: number): string { return this.api.documentUrl(this.claim()!.summary.id, docId); }

  protected paidPct(c: ClaimDetail): number {
    return c.summary.reserve > 0 ? Math.min(100, (c.summary.paid / c.summary.reserve) * 100) : 0;
  }

  protected canEditMoney(c: ClaimDetail): boolean { return !['Closed', 'Rejected'].includes(c.summary.status); }
  protected canPay(c: ClaimDetail): boolean { return ['Approved', 'Settled'].includes(c.summary.status); }
  protected statusLabel(status: ClaimStatus): string {
    return status === 'WaitingForInformation' ? 'Waiting for Information' : status;
  }
  protected hasApprovalEvidence(c: ClaimDetail): boolean {
    const hasPhoto = c.documents.some((document) => document.category === 'Photo');
    const hasEstimateOrInvoice = c.documents.some((document) =>
      document.category === 'Estimate' || document.category === 'Invoice');
    return hasPhoto && hasEstimateOrInvoice;
  }
  protected canChangeStatus(c: ClaimDetail, status: ClaimStatus): boolean {
    return status !== 'Approved' || this.hasApprovalEvidence(c);
  }
  protected fileSize(b: number): string { return b < 1024 * 1024 ? `${Math.max(1, Math.round(b / 1024))} KB` : `${(b / 1048576).toFixed(1)} MB`; }

  // ---- helpers ----

  private ask(data: PromptData): Promise<PromptResult | undefined> {
    return new Promise((resolve) =>
      this.dialog.open<PromptDialog, PromptData, PromptResult>(PromptDialog, { data, autoFocus: 'input, textarea' })
        .afterClosed().subscribe(resolve));
  }

  /** Runs a mutation. On success the response is the fresh claim; on 409 the user is offered a reload. */
  private run(call: Observable<ClaimDetail>, success: string, after?: () => void): void {
    this.busy.set(true);
    call.subscribe({
      next: (c) => { this.claim.set(c); this.busy.set(false); after?.(); this.snack.open(success, undefined, { duration: 3000 }); },
      error: (err) => {
        this.busy.set(false);
        const p = toProblem(err);
        if (p.stale) {
          this.snack.open(p.message, 'Reload', { duration: 15000 }).onAction().subscribe(() => this.load());
        } else this.snack.open(p.message, 'OK', { duration: 8000 });
      },
    });
  }
}
