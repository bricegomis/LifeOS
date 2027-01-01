import { Component, computed, inject, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatCheckboxModule } from '@angular/material/checkbox'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { bagColor, bagIcon, cardLabel, MAX_BLANK_CARDS, previewLabel, previewSheets } from './bag-rules'
import { TasksApiService } from './tasks-api.service'
import type { BagDto } from './tasks.models'

/** The bags to choose from and the ones ticked at first. Closes with `true` once the PDF is made. */
export interface BagCardsDialogData { bags: BagDto[], selected: string[] }

/**
 * « Générer les fiches » (ADR 0051): the bags to print, some blank cards, and what the sheets will look like. The API builds
 * the PDF from the lists as they are, which opens in a new tab to be printed.
 */
@Component({
  selector: 'app-bag-cards-dialog',
  standalone: true,
  imports: [EditorFrameComponent, MatButtonModule, MatCheckboxModule, MatIconModule],
  template: `
    <app-editor-frame heading="Fiches à imprimer" formId="cards-form" saveLabel="Générer" [busy]="busy()" [error]="error()">
      <form id="cards-form" class="lo-form" (submit)="$event.preventDefault(); generate()">
        <div class="bags" role="group" aria-label="Sacs à imprimer">
          @for (bag of data.bags; track bag.id) {
            <div class="bag">
              <mat-checkbox [checked]="selected().includes(bag.id)" (change)="toggle(bag.id)">
                <span class="bag-name"><span class="badge" [style.background]="color(bag.color)"><mat-icon [svgIcon]="icon(bag.icon)" /></span>{{ bag.name }}</span>
              </mat-checkbox>
              <span class="lo-tag" [class.is-ok]="bag.cardState === 'current'" [class.is-warn]="bag.cardState === 'stale'">{{ card(bag) }}</span>
            </div>
          } @empty { <p class="lo-help">Aucun sac pour l’instant : tu peux imprimer des fiches vierges, à remplir à la main.</p> }
        </div>
        <div class="blank" role="group" aria-label="Fiches vierges">
          <span class="blank-label">Fiches vierges</span>
          <button mat-icon-button type="button" [disabled]="blank() === 0" (click)="blank.set(blank() - 1)" aria-label="Une fiche vierge de moins"><mat-icon svgIcon="remove" /></button>
          <strong aria-live="polite">{{ blank() }}</strong>
          <button mat-icon-button type="button" [disabled]="blank() === max" (click)="blank.set(blank() + 1)" aria-label="Une fiche vierge de plus"><mat-icon svgIcon="add" /></button>
        </div>
        @if (sheets().length) {
          <div class="preview">
            <strong role="status">{{ label() }}</strong>
            <div class="sheets" aria-hidden="true">
              @for (sheet of sheets(); track $index) {
                <div class="sheet"><span>Recto</span>
                  <div class="page">
                    @for (place of sheet.front; track $index) {
                      <div class="place">@if (place) { @if (place.icon) { <mat-icon [svgIcon]="icon(place.icon)" [style.color]="color(place.color!)" /> } @else { <span>Vierge</span> } }</div>
                    }
                  </div>
                </div>
                <div class="sheet"><span>Verso</span>
                  <div class="page">
                    @for (place of sheet.back; track $index) {
                      <div class="place" [style.background]="place?.color ? color(place!.color!) : null">
                        @if (place) { @if (place.icon) { <mat-icon [svgIcon]="icon(place.icon)" /> } @else { <span>Blanc</span> } }</div>
                    }
                  </div>
                </div>
              }
            </div>
            <p class="lo-help">À l’impression : recto verso, <strong>retourner sur le bord long</strong>, échelle 100 %.</p>
          </div>
        }
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .bags { display: flex; flex-direction: column; gap: 4px; }
    .bag { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
    .bag-name { display: flex; align-items: center; gap: 12px; font: var(--mat-sys-body-large); }
    .badge { display: grid; width: 36px; height: 36px; flex: none; place-items: center; border-radius: 9px; color: var(--lo-on-bag); }
    .badge mat-icon { width: 22px; height: 22px; }
    .blank { display: flex; align-items: center; gap: 8px; font: var(--mat-sys-body-large); }
    .blank-label { flex: 1 1 auto; }
    .blank strong { min-width: 24px; text-align: center; }
    .preview { display: flex; flex-direction: column; gap: 12px; padding: 16px; border-radius: 12px; background: var(--mat-sys-surface-container); }
    .sheets { display: grid; max-width: 360px; grid-template-columns: 1fr 1fr; gap: 12px; }
    .sheet { display: flex; flex-direction: column; gap: 4px; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-label-medium); }
    /* Paper stays white in the dark theme too. */
    .page { display: grid; aspect-ratio: 210 / 297; grid-template: 1fr 1fr / 1fr 1fr; background: var(--lo-on-bag); color: var(--lo-bag-grey); }
    .place { display: grid; place-items: center; outline: 1px dashed var(--mat-sys-outline); }
    .sheet:nth-child(even) .place mat-icon { color: var(--lo-on-bag); }
    .place mat-icon { width: 32px; height: 32px; }
  `],
})
export class BagCardsDialogComponent {
  private readonly api = inject(TasksApiService)
  private readonly ref = inject<MatDialogRef<BagCardsDialogComponent, boolean>>(MatDialogRef)
  readonly data = inject<BagCardsDialogData>(MAT_DIALOG_DATA)
  readonly max = MAX_BLANK_CARDS
  readonly selected = signal(this.data.selected)
  readonly blank = signal(0)
  readonly busy = signal(false)
  readonly error = signal('')
  private readonly chosen = computed(() => this.data.bags.filter(bag => this.selected().includes(bag.id)))
  readonly sheets = computed(() => previewSheets(this.chosen(), this.blank()))
  readonly label = computed(() => previewLabel(this.sheets()))
  readonly icon = bagIcon
  readonly color = bagColor
  readonly card = cardLabel

  toggle(id: string): void { this.selected.update(ids => ids.includes(id) ? ids.filter(other => other !== id) : [...ids, id]) }

  async generate(): Promise<void> {
    if (!this.sheets().length) { this.error.set('Choisis au moins un sac ou une fiche vierge.'); return }
    // Opened before the request so that Safari keeps it as a user action.
    const tab = globalThis.open('', '_blank')
    this.busy.set(true)
    this.error.set('')
    try {
      const url = URL.createObjectURL(await firstValueFrom(this.api.bagCards(this.chosen().map(bag => bag.id), this.blank())))
      if (tab) tab.location.href = url
      else globalThis.location.assign(url)
      setTimeout(() => URL.revokeObjectURL(url), 60_000)
      this.ref.close(true)
    } catch (error) { tab?.close(); this.error.set(await failure(error)) }
    finally { this.busy.set(false) }
  }
}

/** The API's message: asked as a file, its error body comes as a file too. */
async function failure(error: unknown): Promise<string> {
  const body = (error as { error?: unknown }).error
  if (!(body instanceof Blob)) return apiErrorMessage(error)
  try { return (JSON.parse(await body.text()) as { detail?: string }).detail ?? 'Le PDF n’a pas pu être généré.' }
  catch { return 'Le PDF n’a pas pu être généré.' }
}
