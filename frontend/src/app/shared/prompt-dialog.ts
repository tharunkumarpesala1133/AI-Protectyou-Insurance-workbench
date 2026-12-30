import { Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';

export interface PromptData {
  title: string;
  message?: string;
  amountLabel?: string;
  amountInitial?: number;
  textLabel?: string;
  textRequired?: boolean;
  confirmLabel: string;
}
export interface PromptResult { amount?: number; text?: string }

/** One small reusable dialog for "ask for an amount and/or a reason, then confirm". */
@Component({
  selector: 'app-prompt-dialog',
  imports: [FormsModule, MatDialogModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <mat-dialog-content class="content">
      @if (data.message) { <p class="msg">{{ data.message }}</p> }
      @if (data.amountLabel) {
        <mat-form-field appearance="outline">
          <mat-label>{{ data.amountLabel }}</mat-label>
          <input matInput type="number" min="0" step="0.01" [(ngModel)]="amount" name="amount" />
        </mat-form-field>
      }
      @if (data.textLabel) {
        <mat-form-field appearance="outline">
          <mat-label>{{ data.textLabel }}{{ data.textRequired ? ' (required)' : '' }}</mat-label>
          <textarea matInput rows="3" maxlength="500" [(ngModel)]="text" name="text"></textarea>
        </mat-form-field>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button mat-dialog-close>Cancel</button>
      <button mat-flat-button [disabled]="!valid()" (click)="confirm()">{{ data.confirmLabel }}</button>
    </mat-dialog-actions>
  `,
  styles: `.content { display: flex; flex-direction: column; min-width: 340px; padding-top: 8px; } .msg { margin: 0 0 12px; }`,
})
export class PromptDialog {
  protected readonly data = inject<PromptData>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<PromptDialog, PromptResult>>(MatDialogRef);
  protected amount: number | null = this.data.amountInitial ?? null;
  protected text = '';

  protected valid(): boolean {
    if (this.data.amountLabel && !(this.amount !== null && this.amount > 0)) return false;
    if (this.data.textRequired && !this.text.trim()) return false;
    return true;
  }

  protected confirm(): void {
    this.ref.close({
      amount: this.data.amountLabel ? Number(this.amount) : undefined,
      text: this.text.trim() || undefined,
    });
  }
}
