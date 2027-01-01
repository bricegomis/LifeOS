import { Component, computed, effect, inject, signal, untracked } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { ListPageComponent, matchesQuery } from '@/app/shared/ui/list-page.component'
import { BagCardsDialogComponent, type BagCardsDialogData } from './bag-cards-dialog.component'
import { BagDialogComponent, type BagDialogData } from './bag-dialog.component'
import { bagColor, bagIcon, cardLabel, contentLabel, packing } from './bag-rules'
import { TasksApiService } from './tasks-api.service'
import type { BagDto } from './tasks.models'

/** The household's « Prêt à partir » bags (ADR 0051): reusable checklists, and the state of their printed card. */
@Component({
  selector: 'app-bags-page',
  standalone: true,
  imports: [ListPageComponent, MatButtonModule, MatIconModule, RouterLink],
  template: `
    <app-list-page heading="Prêt à partir" intro="Tes sacs, à cocher en les préparant ou à imprimer en fiches." addLabel="Ajouter un sac"
      archivedLabel="Afficher les sacs archivés" [(query)]="query" [(showArchived)]="archived" (add)="add()">
      @if (!archived()) {
        <button pageActions mat-stroked-button type="button" [disabled]="!loaded() || !!error()" (click)="print()"><mat-icon svgIcon="print" />Générer les fiches</button>
      }
      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (loaded() && !error()) {
        @if (shown().length) {
          <div class="cards">
            @for (bag of shown(); track bag.id) {
              <a class="lo-card card" [routerLink]="['/tasks/bag', bag.id]">
                <span class="badge" [style.background]="color(bag.color)"><mat-icon [svgIcon]="icon(bag.icon)" /></span>
                <span class="text">
                  <span class="name">{{ bag.name }}</span>
                  <span class="lo-muted">{{ content(bag) }}@if (started(bag); as done) { · {{ done }} dans le sac }</span>
                  @if (!bag.archived) { <span class="lo-tag state" [class.is-ok]="bag.cardState === 'current'" [class.is-warn]="bag.cardState === 'stale'">{{ card(bag) }}</span> }
                </span>
                <mat-icon svgIcon="chevron_right" class="go" />
              </a>
            }
          </div>
        } @else {
          <p class="lo-empty">{{ bags().length ? 'Aucun résultat.' : archived() ? 'Aucun sac archivé.' : 'Aucun sac. Ajoute par exemple « Sac de piscine ».' }}</p>
        }
      }
    </app-list-page>
  `,
  styles: [`
    .cards { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(300px, 100%), 1fr)); gap: 12px; }
    .card { display: flex; align-items: center; gap: 14px; padding: 12px; color: inherit; text-decoration: none; }
    .card:hover { background: color-mix(in srgb, var(--mat-sys-on-surface) 6%, transparent); }
    .card:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; }
    .badge { display: grid; width: 52px; height: 52px; flex: none; place-items: center; border-radius: 12px; color: var(--lo-on-bag); }
    .badge mat-icon { width: 30px; height: 30px; }
    .text { display: flex; min-width: 0; flex: 1 1 auto; flex-direction: column; gap: 3px; }
    .name { font: var(--mat-sys-title-medium); overflow-wrap: anywhere; }
    .state { align-self: flex-start; }
    .go { flex: none; color: var(--mat-sys-on-surface-variant); }
  `],
})
export class BagsPageComponent {
  private readonly api = inject(TasksApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  readonly query = signal('')
  readonly archived = signal(false)
  readonly bags = signal<BagDto[]>([])
  readonly loaded = signal(false)
  readonly error = signal('')
  readonly shown = computed(() => this.bags().filter(bag => matchesQuery([bag.name, ...bag.items.map(item => item.label)].join(' '), this.query())))
  readonly icon = bagIcon
  readonly color = bagColor
  readonly card = cardLabel
  readonly content = contentLabel

  constructor() {
    effect(() => { this.archived(); untracked(() => void this.load()) })
  }

  /** « 3 sur 6 », once something is ticked. */
  started(bag: BagDto): string {
    const { done, total } = packing(bag)
    return done ? `${done} sur ${total}` : ''
  }

  async add(): Promise<void> {
    const bag = await firstValueFrom(openEditor<BagDialogComponent, BagDialogData, BagDto>(this.dialog, BagDialogComponent, { bag: null }).afterClosed())
    if (!bag) return
    this.snack.open('Sac ajouté', undefined, { duration: 4000 })
    await this.router.navigate(['/tasks/bag', bag.id])
  }

  async print(): Promise<void> {
    const printed = await firstValueFrom(openEditor<BagCardsDialogComponent, BagCardsDialogData, boolean>(this.dialog, BagCardsDialogComponent,
      { bags: this.bags(), selected: this.bags().filter(bag => bag.cardState !== 'current').map(bag => bag.id) }).afterClosed())
    if (printed) await this.load()
  }

  private async load(): Promise<void> {
    const archived = this.archived()
    try {
      const bags = await firstValueFrom(this.api.bags(archived))
      if (archived !== this.archived()) return
      this.bags.set(bags)
      this.error.set('')
    } catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loaded.set(true) }
  }
}
