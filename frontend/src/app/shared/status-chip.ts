import { Component, computed, input } from '@angular/core';

/** Small coloured pill used for claim status and priority. Colour is never the only signal: the text is always shown. */
@Component({
  selector: 'app-chip',
  template: `<span class="chip" [class]="cls()">{{ text() }}</span>`,
  styles: `
    .chip { display: inline-block; padding: 2px 10px; border-radius: 12px; font-size: 12px; font-weight: 500; white-space: nowrap; }
    .s-New { background: #e3f2fd; color: #0d47a1; }
    .s-Triage { background: #ede7f6; color: #4527a0; }
    .s-WaitingForInformation { background: #e0f7fa; color: #006064; }
    .s-Investigating { background: #fff3e0; color: #e65100; }
    .s-Approved { background: #e8f5e9; color: #1b5e20; }
    .s-Settled { background: #e0f2f1; color: #004d40; }
    .s-Closed { background: #eceff1; color: #37474f; }
    .s-Rejected { background: #ffebee; color: #b71c1c; }
    .s-High { background: #ffebee; color: #b71c1c; }
    .s-Medium { background: #fff8e1; color: #8d6e00; }
    .s-Low { background: #eceff1; color: #37474f; }
    .s-Pending { background: #fff8e1; color: #8d6e00; }
    .s-Sent { background: #e8f5e9; color: #1b5e20; }
    .s-Failed { background: #ffebee; color: #b71c1c; }
  `,
})
export class Chip {
  readonly label = input.required<string>();
  protected readonly cls = computed(() => `s-${this.label()}`);
  protected readonly text = computed(() =>
    this.label() === 'WaitingForInformation' ? 'Waiting for Information' : this.label());
}
