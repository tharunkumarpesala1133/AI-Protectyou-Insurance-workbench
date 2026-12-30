import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', title: 'Workbench', loadComponent: () => import('./features/dashboard/dashboard').then((m) => m.Dashboard) },
  { path: 'claims/:id', title: 'Claim', loadComponent: () => import('./features/claim-detail/claim-detail').then((m) => m.ClaimDetailPage) },
  { path: '**', redirectTo: '' },
];
