import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MatButtonToggleModule } from '@angular/material/button-toggle'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { matchesQuery } from '@/app/shared/ui/list-page.component'
import { FoodApiService } from '../food-api.service'
import type { FoodDto } from '../food.models'
import { FoodImageComponent } from '../shared/food-image.component'
import { parisToday } from '@/app/core/paris-day'
import { runAndClose } from './dialog-run'
import { NeedsApiService } from './needs-api.service'
import type { NeedEntryDto, NeedRuleDto, TrialVerdict } from './needs.models'
import { clean, VERDICTS } from './needs-rules'

export interface NeedTrialDialogData { rule: NeedRuleDto, entry: NeedEntryDto | null }

/**
 * Notes or edits a reintroduction trial (ADR 0030). The tested food is picked among the library's active foods (a real link,
 * shown on the food page); without one, the dish says what was eaten.
 */
@Component({
  selector: 'app-need-trial-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FoodImageComponent, FormsModule, MatButtonModule, MatButtonToggleModule, MatFormFieldModule,
    MatIconModule, MatInputModule],
  template: `
    <app-editor-frame [heading]="(entry ? 'Modifier l’essai — ' : 'Noter un essai — ') + data.rule.subject" formId="need-trial-form"
      [saveLabel]="entry ? 'Enregistrer' : 'Noter'" [busy]="busy()" [dirty]="dirty()" [error]="error()"
      [dangerLabel]="entry ? 'Retirer du journal' : ''" dangerIcon="delete" (danger)="remove()">
      <form id="need-trial-form" class="lo-form" (ngSubmit)="save()">
        @if (data.rule.step) { <p class="lo-help">Palier actuel : {{ data.rule.step }}</p> }
        <div class="lo-field-group">
          <span class="lo-field-label">Aliment testé</span>
          @if (picked(); as food) {
            <div class="lo-row picked">
              <span class="lo-row-main">
                <app-food-image [path]="'/food/foods/' + food.id + '/image'" [hasImage]="food.hasImage" [version]="food.updatedAt" [name]="food.name" width="40px" height="40px" />
                <span class="lo-row-text"><span class="lo-row-title">{{ food.name }}</span>
                  @if (food.isArchived) { <span class="lo-row-sub">Archivé</span> }</span>
              </span>
              <button mat-icon-button type="button" (click)="pick(null)" aria-label="Retirer l’aliment" title="Retirer l’aliment"><mat-icon svgIcon="close" /></button>
            </div>
          } @else {
            <mat-form-field appearance="outline" subscriptSizing="dynamic">
              <mat-label>Chercher dans la bibliothèque</mat-label>
              <mat-icon matPrefix svgIcon="search" />
              <input matInput type="search" name="search" [ngModel]="search()" (ngModelChange)="search.set($event)" />
            </mat-form-field>
            @if (search().trim()) {
              <div class="lo-list">
                @for (food of matches(); track food.id) {
                  <div class="lo-row">
                    <button type="button" class="lo-row-main" (click)="pick(food)">
                      <app-food-image [path]="'/food/foods/' + food.id + '/image'" [hasImage]="food.hasImage" [version]="food.updatedAt" [name]="food.name" width="40px" height="40px" />
                      <span class="lo-row-text"><span class="lo-row-title">{{ food.name }}</span></span>
                    </button>
                  </div>
                } @empty { <p class="lo-empty">Aucun aliment ne correspond. Décris le plat ci-dessous.</p> }
              </div>
            }
            @if (loadError()) { <p class="lo-error" role="alert">{{ loadError() }}</p> }
            <p class="lo-help">Relier l’aliment permet de retrouver ses essais sur sa fiche. Sans aliment, décris le plat.</p>
          }
        </div>
        <mat-form-field appearance="outline">
          <mat-label>{{ values.foodId ? 'Plat ou précision (facultatif)' : 'Plat' }}</mat-label>
          <input matInput name="what" maxlength="200" placeholder="Ex. dhal, soupe, houmous" [(ngModel)]="values.what" />
        </mat-form-field>
        <div class="lo-form-row">
          <mat-form-field appearance="outline">
            <mat-label>Portion (facultatif)</mat-label>
            <input matInput name="portion" maxlength="100" placeholder="Ex. 40 g crues" [(ngModel)]="values.portion" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>Jour</mat-label>
            <input matInput type="date" name="date" required [max]="todayValue" [(ngModel)]="values.date" />
          </mat-form-field>
        </div>
        <div class="lo-field-group">
          <span class="lo-field-label" id="trial-verdict">Comment ça a passé</span>
          <mat-button-toggle-group name="verdict" aria-labelledby="trial-verdict" [(ngModel)]="values.verdict" hideSingleSelectionIndicator class="wrap">
            @for (v of verdicts; track v.value) { <mat-button-toggle [value]="v.value"><mat-icon [svgIcon]="v.icon" />{{ v.label }}</mat-button-toggle> }
          </mat-button-toggle-group>
        </div>
        <mat-form-field appearance="outline">
          <mat-label>Note (facultatif)</mat-label>
          <textarea matInput name="note" rows="3" maxlength="500" placeholder="Ex. ballonnements le soir" [(ngModel)]="values.note"></textarea>
        </mat-form-field>
      </form>
    </app-editor-frame>
  `,
  styles: [`.picked { border: 1px solid var(--mat-sys-outline-variant); border-radius: 12px; padding-right: 4px; }`],
})
export class NeedTrialDialogComponent implements OnInit {
  private readonly needs = inject(NeedsApiService)
  private readonly foodsApi = inject(FoodApiService)
  private readonly ref = inject<MatDialogRef<NeedTrialDialogComponent, string>>(MatDialogRef)
  readonly data = inject<NeedTrialDialogData>(MAT_DIALOG_DATA)
  readonly entry = this.data.entry
  readonly verdicts = VERDICTS
  readonly todayValue = parisToday()
  readonly busy = signal(false)
  readonly error = signal('')
  readonly loadError = signal('')
  readonly foods = signal<FoodDto[]>([])
  readonly search = signal('')
  readonly values: { foodId: string | null, what: string, portion: string, date: string, verdict: TrialVerdict, note: string } = {
    foodId: this.entry?.foodId ?? null, what: this.entry?.what ?? '', portion: this.entry?.portion ?? '',
    date: this.entry?.date ?? this.todayValue, verdict: this.entry?.verdict ?? 'good', note: this.entry?.note ?? '',
  }
  private readonly initial = formSnapshot(this.values)
  private readonly pickedId = signal(this.values.foodId)
  readonly picked = computed(() => {
    const id = this.pickedId()
    if (!id) return null
    return this.foods().find(f => f.id === id)
      ?? (this.entry?.foodId === id ? { id, name: this.entry.foodName ?? '', hasImage: false, updatedAt: '', isArchived: this.entry.foodArchived } as FoodDto : null)
  })
  readonly matches = computed(() => this.foods().filter(f => !f.isArchived && matchesQuery(f.name, this.search()))
    .sort((a, b) => a.name.localeCompare(b.name, 'fr')).slice(0, 8))

  async ngOnInit(): Promise<void> {
    try { this.foods.set(await firstValueFrom(this.foodsApi.foods())) }
    catch (failure) { this.loadError.set(apiErrorMessage(failure)) }
  }

  dirty(): boolean { return hasChanges(this.initial, this.values) }

  pick(food: FoodDto | null): void {
    this.values.foodId = food?.id ?? null
    this.pickedId.set(this.values.foodId)
    this.search.set('')
  }

  save(): Promise<void> {
    const what = clean(this.values.what)
    if (!this.values.foodId && !what) { this.error.set('Choisis l’aliment testé ou décris le plat.'); return Promise.resolve() }
    const request = { date: this.values.date || null, foodId: this.values.foodId, what, portion: clean(this.values.portion),
      verdict: this.values.verdict, note: clean(this.values.note) }
    return runAndClose(this.busy, this.error, this.ref,
      () => this.entry ? this.needs.updateTrial(this.data.rule.id, this.entry.id, request) : this.needs.addTrial(this.data.rule.id, request),
      this.entry ? 'Essai enregistré' : 'Essai noté')
  }

  remove(): Promise<void> {
    if (!this.entry) return Promise.resolve()
    return runAndClose(this.busy, this.error, this.ref, () => this.needs.removeEntry(this.data.rule.id, this.entry!.id), 'Essai retiré du journal')
  }
}
