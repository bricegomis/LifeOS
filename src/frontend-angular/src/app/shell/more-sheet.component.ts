import { Component, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MAT_BOTTOM_SHEET_DATA, MatBottomSheetRef } from '@angular/material/bottom-sheet'
import { MatIconModule } from '@angular/material/icon'
import { RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { isPageOn } from '@/app/core/usages/usages'
import { UsagesService } from '@/app/core/usages/usages.service'
import { moreSummaries, type MoreSummaries } from './more-summaries'

export interface MoreSheetData { today: string, month: string, tabs: string[] }
export type MoreSheetResult = 'sign-out' | undefined

interface MoreEntry { key: keyof MoreSummaries | 'food' | 'videogames' | 'notes' | 'planning' | 'tasks' | 'sport' | 'settings', path: string, label: string, icon: string }

const ENTRIES: MoreEntry[] = [
  { key: 'planning', path: '/planning', label: 'Semainier', icon: 'calendar_month' },
  { key: 'tasks', path: '/tasks', label: 'Tâches', icon: 'task_alt' },
  { key: 'sport', path: '/sports', label: 'Sport', icon: 'fitness_center' },
  { key: 'food', path: '/recipes', label: 'Alimentation', icon: 'restaurant' },
  { key: 'notes', path: '/notes', label: 'Notes', icon: 'stylus_note' },
  { key: 'health', path: '/health', label: 'Santé', icon: 'favorite' },
  { key: 'budget', path: '/budget', label: 'Budget', icon: 'account_balance_wallet' },
  { key: 'reading', path: '/reading', label: 'Livres et BD', icon: 'menu_book' },
  { key: 'screen', path: '/screen', label: 'Films et séries', icon: 'movie' },
  { key: 'games', path: '/games', label: 'Jeux de société', icon: 'casino' },
  { key: 'videogames', path: '/video-games', label: 'Jeux vidéo', icon: 'sports_esports' },
  { key: 'settings', path: '/settings', label: 'Paramètres', icon: 'settings' },
]

/**
 * « Plus » sheet of the phone (ADR 0023): the domains outside the tab bar, each with what waits in it,
 * read from the modules' own endpoints (a failed read just leaves the line empty), and sign-out.
 */
@Component({
  selector: 'app-more-sheet',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink],
  template: `
    <nav class="more" aria-label="Autres domaines">
      <div class="tiles">
        @for (entry of entries; track entry.key) {
          <a class="tile" [routerLink]="entry.path" (click)="ref.dismiss()">
            <mat-icon [svgIcon]="entry.icon" />
            <span class="text"><strong>{{ entry.label }}</strong><span class="sub">{{ sub(entry) }}</span></span>
          </a>
        }
      </div>
      <button mat-button type="button" class="sign-out" (click)="ref.dismiss('sign-out')"><mat-icon svgIcon="logout" />Déconnexion</button>
    </nav>
  `,
  styles: [`
    .more { display: flex; flex-direction: column; gap: 12px; letter-spacing: normal; padding: 8px 0 calc(8px + env(safe-area-inset-bottom)); }
    .tiles { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; }
    .tile {
      display: flex; min-height: 72px; flex-direction: column; gap: 6px; padding: 12px; border: 1px solid var(--mat-sys-outline-variant);
      border-radius: 12px; background: var(--mat-sys-surface); color: var(--mat-sys-on-surface); text-decoration: none;
    }
    .tile mat-icon { color: var(--mat-sys-primary); }
    .text { display: flex; flex-direction: column; gap: 2px; }
    .sub { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
    .sign-out { align-self: flex-start; }
  `],
})
export class MoreSheetComponent implements OnInit {
  readonly ref = inject<MatBottomSheetRef<MoreSheetComponent, MoreSheetResult>>(MatBottomSheetRef)
  private readonly data = inject<MoreSheetData>(MAT_BOTTOM_SHEET_DATA)
  private readonly api = inject(LifeosApiService)
  private readonly usages = inject(UsagesService)
  /** The domains that are on (ADR 0044) and have no tab of their own. */
  readonly entries = ENTRIES.filter(entry => entry.key === 'settings'
    || (isPageOn(entry.path, this.usages.off()) && !this.data.tabs.includes(entry.key)))
  readonly summaries = signal<MoreSummaries>({ health: '', budget: '', reading: '', screen: '', games: '' })

  sub(entry: MoreEntry): string {
    const fixed: Partial<Record<MoreEntry['key'], string>> = {
      settings: 'Profils, Garmin, accès', food: 'Recettes, aliments, besoins', videogames: 'Bibliothèque', notes: 'Pages, idées, à trier',
      planning: 'Repas et séances', tasks: 'Todos et routines', sport: 'Séances et routines',
    }
    return fixed[entry.key] ?? this.summaries()[entry.key as keyof MoreSummaries]
  }

  private shows<T>(usage: string, read: () => Promise<T | null>): Promise<T | null> {
    return this.usages.off().has(usage) ? Promise.resolve(null) : read()
  }

  async ngOnInit(): Promise<void> {
    const read = async <T>(path: string, params: Record<string, string | boolean>): Promise<T | null> => {
      try { return await firstValueFrom(this.api.get<T>(path, params)) } catch { return null }
    }
    const [supplements, operations, books, series, suggestions] = await Promise.all([
      this.shows('health', () => read<{ supplements: { isStopped: boolean, status: { active: boolean }, takenToday: boolean }[] }>('/health/supplements', { includeStopped: false })),
      this.shows('budget', () => read<{ unclassifiedCount: number }>('/budget/operations', { month: this.data.month, filter: 'unclassified' })),
      this.shows('reading', () => read<unknown[]>('/reading/books', { state: 'reading' })),
      this.shows('screen', () => read<{ kind: string }[]>('/screen/titles', { state: 'inprogress', kind: 'series' })),
      this.shows('games', () => read<unknown[]>('/games/board-games', { state: 'suggested' })),
    ])
    this.summaries.set(moreSummaries(supplements?.supplements ?? null, operations?.unclassifiedCount ?? null, books?.length ?? null, series?.length ?? null,
      suggestions?.length ?? null))
  }
}
