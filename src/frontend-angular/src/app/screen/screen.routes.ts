import type { Routes } from '@angular/router'
import { ScreenLibraryPageComponent } from './screen-library-page.component'
import { TitlePageComponent } from './title-page.component'

/** Films and series pages (ADR 0025), loaded on demand from app.routes.ts. */
export const SCREEN_ROUTES: Routes = [
  { path: '', component: ScreenLibraryPageComponent },
  { path: 'title/:id', component: TitlePageComponent },
]
