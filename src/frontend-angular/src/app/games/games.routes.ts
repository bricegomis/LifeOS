import type { Routes } from '@angular/router'
import { GamePageComponent } from './game-page.component'
import { GamesLibraryPageComponent } from './games-library-page.component'

/** Board games pages (ADR 0029), loaded on demand from app.routes.ts. */
export const GAMES_ROUTES: Routes = [
  { path: '', component: GamesLibraryPageComponent },
  { path: 'game/:id', component: GamePageComponent },
]
