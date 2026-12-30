import { Component, inject } from '@angular/core';
import { SessionService } from '../../core/session.service';
import { IntakeDashboard } from '../intake/intake';
import { Workbench } from '../workbench/workbench';

@Component({
  selector: 'app-dashboard',
  imports: [IntakeDashboard, Workbench],
  template: `
    @if (session.role() === 'intake') {
      <app-intake-dashboard />
    } @else {
      <app-workbench />
    }
  `,
})
export class Dashboard {
  protected readonly session = inject(SessionService);
}
