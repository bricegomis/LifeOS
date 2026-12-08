import type { Routes } from '@angular/router'
import { BookPageComponent } from './book-page.component'
import { LibraryPageComponent } from './library-page.component'
import { SeriesPageComponent } from './series-page.component'

/** « Livres et BD » pages (ADR 0022), loaded on demand from app.routes.ts; the series are a tab of the library. */
export const READING_ROUTES: Routes = [
  { path: '', component: LibraryPageComponent },
  { path: 'book/:id', component: BookPageComponent },
  { path: 'series', pathMatch: 'full', redirectTo: '/reading?tab=series' },
  { path: 'series/:id', component: SeriesPageComponent },
]
