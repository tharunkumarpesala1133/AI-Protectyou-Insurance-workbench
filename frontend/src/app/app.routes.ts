import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', title: 'Workbench', loadComponent: () => import('./features/workbench/workbench').then((m) => m.Workbench) },
  { path: 'claims/:id', title: 'Claim', loadComponent: () => import('./features/claim-detail/claim-detail').then((m) => m.ClaimDetailPage) },
  { path: '**', redirectTo: '' },
];
