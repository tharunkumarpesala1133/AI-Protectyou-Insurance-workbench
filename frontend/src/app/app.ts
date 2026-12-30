import { Component, inject } from '@angular/core';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { MatToolbarModule } from '@angular/material/toolbar';
import { Router, RouterLink, RouterOutlet } from '@angular/router';
import { SessionService } from './core/session.service';
import { IntakeDashboard } from './features/intake/intake';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, MatToolbarModule, MatIconModule, MatFormFieldModule, MatSelectModule, IntakeDashboard],
  template: `
    <mat-toolbar class="bar">
      <a routerLink="/" class="brand"><mat-icon>shield</mat-icon> ProtectYou Claims Workbench</a>
      <span class="spacer"></span>
      <mat-form-field appearance="outline" subscriptSizing="dynamic" class="who">
        <mat-label>Demo user</mat-label>
        <mat-select [value]="session.selectedUserKey()" (selectionChange)="selectUser($event.value)">
          @for (user of session.users(); track user.key) {
            <mat-option [value]="user.key">
              {{ user.name }} — {{ user.role === 'intake' ? 'FNOL intake' : 'Adjuster' }}
            </mat-option>
          }
        </mat-select>
      </mat-form-field>
    </mat-toolbar>
    @if (session.loadError(); as err) { <div class="banner" role="alert">{{ err }}</div> }
    @if (session.role() === 'intake') {
      <main><app-intake-dashboard /></main>
    } @else {
      <main><router-outlet /></main>
    }
  `,
  styles: `
    .bar { position: sticky; top: 0; z-index: 10; gap: 12px; }
    .brand { display: flex; align-items: center; gap: 8px; color: inherit; text-decoration: none; font-weight: 500; }
    .spacer { flex: 1; }
    .who { width: 220px; font-size: 14px; margin-top: 8px; }
    .banner { background: #ffebee; color: #b71c1c; padding: 10px 24px; }
    main { padding: 20px 24px 48px; max-width: 1400px; margin: 0 auto; }
  `,
})
export class App {
  private readonly router = inject(Router);
  protected readonly session = inject(SessionService);

  protected selectUser(userKey: string): void {
    this.session.select(userKey);
    if (this.session.role() === 'intake') void this.router.navigateByUrl('/');
  }
}
