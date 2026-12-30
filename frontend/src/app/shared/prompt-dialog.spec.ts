import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { PromptData, PromptDialog } from './prompt-dialog';

function create(data: PromptData) {
  const close = vi.fn();
  TestBed.configureTestingModule({
    providers: [{ provide: MAT_DIALOG_DATA, useValue: data }, { provide: MatDialogRef, useValue: { close } }],
  });
  const cmp = TestBed.createComponent(PromptDialog).componentInstance as unknown as {
    amount: number | null; text: string; valid(): boolean; confirm(): void;
  };
  return { cmp, close };
}

describe('PromptDialog', () => {
  it('requires a positive amount when an amount is asked for', () => {
    const { cmp } = create({ title: 't', amountLabel: 'Amount', confirmLabel: 'Go' });
    expect(cmp.valid()).toBe(false);
    cmp.amount = 0;
    expect(cmp.valid()).toBe(false);
    cmp.amount = 50;
    expect(cmp.valid()).toBe(true);
  });

  it('requires text when marked required', () => {
    const { cmp } = create({ title: 't', textLabel: 'Reason', textRequired: true, confirmLabel: 'Go' });
    cmp.text = '   ';
    expect(cmp.valid()).toBe(false);
    cmp.text = 'Because';
    expect(cmp.valid()).toBe(true);
  });

  it('returns trimmed values on confirm', () => {
    const { cmp, close } = create({ title: 't', amountLabel: 'A', textLabel: 'R', confirmLabel: 'Go' });
    cmp.amount = 12.5;
    cmp.text = ' note ';
    cmp.confirm();
    expect(close).toHaveBeenCalledWith({ amount: 12.5, text: 'note' });
  });
});
