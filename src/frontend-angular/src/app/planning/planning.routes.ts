import type { Routes } from '@angular/router'

export const PLANNING_ROUTES: Routes = [
  { path: '', loadComponent: () => import('./week-page.component').then(m => m.WeekPageComponent), title: 'Semainier' },
  { path: 'review', loadComponent: () => import('./review-page.component').then(m => m.ReviewPageComponent), title: 'Bilan de la semaine' },
]
