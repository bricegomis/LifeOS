import { NgTemplateOutlet } from '@angular/common'
import { ChangeDetectorRef, Component, ElementRef, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { BAG_COLORS, BAG_ICONS, bagColor, bagDraft, bagIcon, bagRequest, type BagItemDraft } from './bag-rules'
import { TasksApiService } from './tasks-api.service'
import type { BagDto } from './tasks.models'

export interface BagDialogData { bag: BagDto | null }

/** Adds or edits a bag (ADR 0051): name, colour, icon, then the items and the optional ones, renamed, moved and removed in place. */
@Component({
  selector: 'app-bag-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, NgTemplateOutlet],
  template: `
    <app-editor-frame [heading]="data.bag ? 'Modifier le sac' : 'Ajouter un sac'" formId="bag-form" [busy]="busy()" [dirty]="dirty()" [error]="error()">
      <form id="bag-form" class="lo-form" (ngSubmit)="save()">
        <mat-form-field appearance="outline">
          <mat-label>Nom</mat-label>
          <input matInput name="name" maxlength="40" autocomplete="off" placeholder="Sac de piscine" required [(ngModel)]="draft.name" />
        </mat-form-field>
        <div class="lo-field-group" role="radiogroup" aria-label="Couleur">
          <span class="lo-field-label">Couleur</span>
          <div class="choices">
            @for (c of colors; track c.value) {
              <button type="button" class="swatch" role="radio" [attr.aria-checked]="draft.color === c.value" [attr.aria-label]="c.label" [title]="c.label"
                [class.is-on]="draft.color === c.value" [style.background]="color(c.value)" (click)="draft.color = c.value">
                @if (draft.color === c.value) { <mat-icon svgIcon="check" /> }</button>
            }
          </div>
        </div>
        <div class="lo-field-group" role="radiogroup" aria-label="Icône">
          <span class="lo-field-label">Icône</span>
          <div class="choices">
            @for (i of icons; track i.value) {
              <button type="button" class="symbol" role="radio" [attr.aria-checked]="draft.icon === i.value" [attr.aria-label]="i.label" [title]="i.label"
                [class.is-on]="draft.icon === i.value" [style.background]="draft.icon === i.value ? color(draft.color) : null" (click)="draft.icon = i.value">
                <mat-icon [svgIcon]="icon(i.value)" /></button>
            }
          </div>
        </div>
        <ng-container *ngTemplateOutlet="list; context: { $implicit: draft.items, title: 'À emporter', key: 'items' }" />
        <ng-container *ngTemplateOutlet="list; context: { $implicit: draft.options, title: 'En option', key: 'options' }" />
      </form>
    </app-editor-frame>

    <ng-template #list let-rows let-title="title" let-key="key">
      <div class="lo-field-group" role="group" [attr.aria-label]="title">
        <h3 class="list-title">{{ title }}</h3>
        @for (row of rows; track row; let i = $index, first = $first, last = $last) {
          <div class="row">
            <mat-form-field appearance="outline" subscriptSizing="dynamic">
              <input matInput [attr.data-row]="key + i" maxlength="200" autocomplete="off" enterkeyhint="next" [attr.aria-label]="title + ', élément ' + (i + 1)"
                [(ngModel)]="row.label" [ngModelOptions]="{ standalone: true }" (keydown.enter)="addAfter($event, rows, key, i)" />
            </mat-form-field>
            <button mat-icon-button type="button" [disabled]="first" (click)="move(rows, i, -1)" [attr.aria-label]="'Monter ' + row.label"><mat-icon svgIcon="arrow_upward" /></button>
            <button mat-icon-button type="button" [disabled]="last" (click)="move(rows, i, 1)" [attr.aria-label]="'Descendre ' + row.label"><mat-icon svgIcon="arrow_downward" /></button>
            <button mat-icon-button type="button" (click)="rows.splice(i, 1)" [attr.aria-label]="'Supprimer ' + row.label"><mat-icon svgIcon="delete" /></button>
          </div>
        }
        <button mat-button type="button" class="add" (click)="insert(rows, key, rows.length)"><mat-icon svgIcon="add" />{{ key === 'items' ? 'Ajouter un élément' : 'Ajouter une option' }}</button>
      </div>
    </ng-template>
  `,
  styles: [`
    .choices { display: flex; flex-wrap: wrap; gap: 8px; }
    .swatch, .symbol { display: grid; width: 44px; height: 44px; padding: 0; place-items: center; cursor: pointer; }
    .swatch { border: 3px solid var(--mat-sys-surface-container-high); border-radius: 50%; color: var(--lo-on-bag); }
    .swatch.is-on { outline: 2px solid var(--mat-sys-on-surface); }
    .symbol { border: 1px solid var(--mat-sys-outline-variant); border-radius: 12px; background: var(--mat-sys-surface); color: var(--mat-sys-on-surface-variant); }
    .symbol.is-on { border-color: transparent; color: var(--lo-on-bag); }
    .swatch:focus-visible, .symbol:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .list-title { margin: 8px 0 0; font: var(--mat-sys-title-small); }
    .row { display: flex; align-items: center; }
    .row mat-form-field { min-width: 0; flex: 1 1 auto; margin-right: 4px; }
    .row button { flex: none; }
    .add { align-self: flex-start; }
    @media (max-width: 480px) { .row button { --mat-icon-button-state-layer-size: 40px; width: 40px; padding: 8px; } }
  `],
})
export class BagDialogComponent {
  private readonly api = inject(TasksApiService)
  private readonly ref = inject<MatDialogRef<BagDialogComponent, BagDto>>(MatDialogRef)
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef)
  private readonly changes = inject(ChangeDetectorRef)
  readonly data = inject<BagDialogData>(MAT_DIALOG_DATA)
  readonly draft = bagDraft(this.data.bag)
  private readonly initial = formSnapshot(this.draft)
  readonly icons = BAG_ICONS
  readonly colors = BAG_COLORS
  readonly icon = bagIcon
  readonly color = bagColor
  readonly busy = signal(false)
  readonly error = signal('')

  dirty(): boolean { return hasChanges(this.initial, this.draft) }

  move(rows: BagItemDraft[], index: number, by: number): void {
    const [moved] = rows.splice(index, 1)
    if (moved) rows.splice(index + by, 0, moved)
  }

  /** Enter writes the next item instead of saving the window. */
  addAfter(event: Event, rows: BagItemDraft[], key: string, index: number): void {
    event.preventDefault()
    if (rows[index]?.label.trim()) this.insert(rows, key, index + 1)
  }

  insert(rows: BagItemDraft[], key: string, index: number): void {
    rows.splice(index, 0, { id: null, label: '' })
    // Shown at once: iOS opens the keyboard only for a field focused during the touch itself.
    this.changes.detectChanges()
    this.host.nativeElement.querySelector<HTMLInputElement>(`[data-row="${key}${index}"]`)?.focus()
  }

  async save(): Promise<void> {
    const request = bagRequest(this.draft)
    if (typeof request === 'string') { this.error.set(request); return }
    this.busy.set(true)
    this.error.set('')
    try {
      this.ref.close(await firstValueFrom(this.data.bag ? this.api.updateBag(this.data.bag.id, request) : this.api.createBag(request)))
    } catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.busy.set(false) }
  }
}
