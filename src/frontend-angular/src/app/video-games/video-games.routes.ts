import type { Routes } from '@angular/router'
import { VideoGamePageComponent } from './video-game-page.component'
import { VideoGamesLibraryPageComponent } from './video-games-library-page.component'

/** Video games pages (ADR 0042), loaded on demand from app.routes.ts. */
export const VIDEO_GAMES_ROUTES: Routes = [
  { path: '', component: VideoGamesLibraryPageComponent },
  { path: 'game/:id', component: VideoGamePageComponent },
]
