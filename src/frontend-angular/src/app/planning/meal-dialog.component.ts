import { TextFieldModule } from '@angular/cdk/text-field'
import { Component, inject, OnInit, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MatCheckboxModule } from '@angular/material/checkbox'
import { MAT_DIALOG_DATA, type MatDialog, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatSelectModule } from '@angular/material/select'
import { Router } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { parisToday } from '@/app/core/paris-day'
import { ConfirmService } from '@/app/shared/ui/confirm'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { PlanningApiService } from './planning-api.service'
import { MealElementsComponent } from './meal-elements.component'
import type { MealMoment, MealProfile, PlannedMealDto } from './planning.models'
import { addDays, type CalendarDay, daysFrom, mealDraft, mealRequest, minutesOf, momentAt, momentLabel, mondayOf, PLACES } from './planner-rules'

export interface MealDialogData {
  meal: PlannedMealDto | null
  date: string
  moment: MealMoment
  /** Start of a new meal, in minutes; the usual time of its moment when omitted. */
  start?: number
  days: CalendarDay[]
  profiles: MealProfile[]
  /** Whether the meal can also be dragged (computer). */
  draggable: boolean
}
export interface MealDialogResult { message: string }

/** Opens the window of a meal, movable from the week before its day to the week after. */
export function openMealDialog(dialog: MatDialog, data: Omit<MealDialogData, 'days'>): MatDialogRef<MealDialogComponent, MealDialogResult> {
  return openEditor<MealDialogComponent, MealDialogData, MealDialogResult>(dialog, MealDialogComponent, { ...data, days: daysFrom(addDays(mondayOf(data.date), -7), 21) })
}

/**
 * A meal of the Semainier (ADR 0035): day, start and end, « Rien à prévoir », place, people present, what is eaten
 * (`MealElementsComponent`) and a note. A meal Claude proposes is accepted, with the changes
 * made here, refused with an optional reason Claude reads, or left for later.
 */
@Component({
  selector: 'app-meal-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule,
    MealElementsComponent, TextFieldModule],
  template: `
    <app-editor-frame [heading]="heading" formId="meal-form" [saveLabel]="saveLabel()" [cancelLabel]="proposed ? 'Plus tard' : 'Annuler'"
      [busy]="busy()" [dirty]="dirty()" [error]="error()" [dangerLabel]="proposed ? 'Refuser' : meal ? 'Supprimer le repas' : ''"
      [dangerIcon]="proposed ? 'close' : 'delete'" (danger)="proposed ? refuse() : remove()">
      <form id="meal-form" class="lo-form" (ngSubmit)="save()">
        @if (proposed) {
          <p class="lo-notice proposal"><mat-icon svgIcon="star_shine" />Proposé par Claude. Accepté, il remplace le repas prévu à ce moment ;
            refusé, le repas prévu reste.</p>
        }
        @if (canSkip) {
          <div class="skip">
            @if (meal?.skipped) {
              <span class="lo-tag is-off">Pas pris</span>
              <button mat-stroked-button type="button" [disabled]="busy()" (click)="setSkipped(false)"><mat-icon svgIcon="check" />Finalement pris</button>
            } @else {
              <button mat-stroked-button type="button" [disabled]="busy()" (click)="setSkipped(true)"><mat-icon svgIcon="close" />Pas pris</button>
              <span class="lo-help">Sans rien dire, le repas compte comme pris.</span>
            }
          </div>
        }
        <div class="lo-form-row">
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Jour</mat-label>
            <mat-select name="date" [(ngModel)]="draft.date">
              @for (d of data.days; track d.date) { <mat-option [value]="d.date">{{ d.label }}</mat-option> }
            </mat-select>
          </mat-form-field>
          <mat-form-field appearance="outline" subscriptSizing="dynamic" class="time">
            <mat-label>Début</mat-label>
            <input matInput type="time" name="start" step="900" min="06:00" max="20:45" required [(ngModel)]="draft.start" />
          </mat-form-field>
          <mat-form-field appearance="outline" subscriptSizing="dynamic" class="time">
            <mat-label>Fin</mat-label>
            <input matInput type="time" name="end" step="900" min="06:15" max="21:00" required [(ngModel)]="draft.end" />
          </mat-form-field>
        </div>
        <span class="lo-help">{{ momentHint() }}</span>

        <mat-checkbox name="nothing" [(ngModel)]="draft.nothing">Rien à prévoir (restaurant, invités…) : Claude ne remplit pas ce repas</mat-checkbox>
        @if (draft.nothing) {
          <mat-form-field appearance="outline">
            <mat-label>Précision</mat-label>
            <textarea matInput name="nothingNote" cdkTextareaAutosize cdkAutosizeMinRows="1" cdkAutosizeMaxRows="6" maxlength="200" placeholder="Ex. au restaurant"
              [(ngModel)]="draft.nothingNote"></textarea>
          </mat-form-field>
        } @else {
          <div class="lo-field-group">
            <span class="lo-field-label">Lieu</span>
            <div class="lo-chips" role="group" aria-label="Lieu">
              @for (p of places; track p.id) {
                <button type="button" class="lo-filter-chip" [class.is-on]="draft.place === p.id" [attr.aria-pressed]="draft.place === p.id"
                  (click)="draft.place = p.id"><mat-icon [svgIcon]="draft.place === p.id ? 'check' : p.icon" />{{ p.label }}</button>
              }
            </div>
          </div>
          <div class="lo-field-group">
            <span class="lo-field-label">Présents</span>
            <div class="lo-chips" role="group" aria-label="Présents">
              @for (p of data.profiles; track p.id) {
                <button type="button" class="lo-filter-chip" [class.is-on]="present(p.id)" [attr.aria-pressed]="present(p.id)"
                  (click)="togglePerson(p.id)"><mat-icon [svgIcon]="present(p.id) ? 'check' : 'person'" />{{ p.displayName }}</button>
              }
            </div>
          </div>

          <app-meal-elements [draft]="draft" [meal]="meal" [nearby]="nearby()" (foodOpened)="openFood($event)" />
        }

        <mat-form-field appearance="outline">
          <mat-label>Note</mat-label>
          <textarea matInput name="note" cdkTextareaAutosize cdkAutosizeMinRows="2" cdkAutosizeMaxRows="20" maxlength="500" placeholder="Ex. les enfants arrivent"
            [(ngModel)]="draft.note"></textarea>
        </mat-form-field>
        @if (proposed) {
          <mat-form-field appearance="outline">
            <mat-label>Raison si tu refuses (facultatif)</mat-label>
            <textarea matInput name="reason" cdkTextareaAutosize cdkAutosizeMinRows="1" cdkAutosizeMaxRows="8" maxlength="500" placeholder="Claude la lira"
              [(ngModel)]="reason"></textarea>
          </mat-form-field>
        }
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .time { max-width: 130px; }
    .skip { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 12px; }
    .proposal { display: flex; gap: 8px; align-items: center; }
  `],
})
export class MealDialogComponent implements OnInit {
  private readonly api = inject(PlanningApiService)
  private readonly confirm = inject(ConfirmService)
  private readonly router = inject(Router)
  private readonly ref = inject<MatDialogRef<MealDialogComponent, MealDialogResult>>(MatDialogRef)
  readonly data = inject<MealDialogData>(MAT_DIALOG_DATA)
  readonly meal = this.data.meal
  readonly proposed = this.meal?.state === 'pending'
  /** « Pas pris » : a meal of the plan, today or before. */
  readonly canSkip = this.meal?.state === 'planned' && !this.meal.nothing && this.meal.date <= parisToday()
  readonly places = PLACES
  readonly busy = signal(false)
  readonly error = signal('')
  /** The meals of the days around, whose dishes may have something left. */
  readonly nearby = signal<PlannedMealDto[]>([])
  readonly draft = mealDraft(this.meal, this.data.date, this.data.moment, this.data.profiles[0]?.id ?? null, this.data.start)
  reason = ''
  private readonly initial = formSnapshot(this.draft)
  readonly heading = this.meal ? (this.proposed ? 'Repas proposé' : 'Repas') : 'Ajouter un repas'

  ngOnInit(): void {
    firstValueFrom(this.api.meals(addDays(this.data.date, -7), addDays(this.data.date, 7)))
      .then(list => this.nearby.set(list.filter(m => m.id !== this.meal?.id)), () => undefined)
  }

  dirty(): boolean { return hasChanges(this.initial, this.draft) }
  saveLabel(): string { return this.proposed ? (this.dirty() ? 'Accepter avec mes changements' : 'Accepter') : this.meal ? 'Enregistrer' : 'Ajouter' }
  momentHint(): string {
    const moment = this.draft.start ? momentLabel(momentAt(minutesOf(this.draft.start))) : ''
    return `${moment} · ${this.data.draggable ? 'tu peux aussi glisser le repas, ou ses bords pour la durée.' : 'par défaut 8:00, 12:30 ou 18:30, pendant 1 h.'}`
  }
  present(id: string): boolean { return this.draft.profileIds.includes(id) }
  togglePerson(id: string): void {
    this.draft.profileIds = this.present(id) ? this.draft.profileIds.filter(p => p !== id) : [...this.draft.profileIds, id]
  }

  async openFood(foodId: string): Promise<void> {
    if (this.dirty() && !await this.confirm.ask({ message: 'Quitter ce repas sans enregistrer tes changements ?', confirmLabel: 'Quitter', cancelLabel: 'Rester', danger: true })) return
    this.ref.close()
    await this.router.navigate(['/foods', foodId])
  }

  async save(): Promise<void> {
    if (this.busy()) return
    const request = mealRequest(this.draft)
    if (typeof request === 'string') { this.error.set(request); return }
    await this.run(async () => {
      if (this.proposed) {
        if (this.dirty()) await firstValueFrom(this.api.update(this.meal!.id, request))
        await firstValueFrom(this.api.accept(this.meal!.id))
        return this.dirty() ? 'Repas modifié et accepté' : 'Repas accepté'
      }
      if (this.meal) { await firstValueFrom(this.api.update(this.meal.id, request)); return 'Repas enregistré' }
      await firstValueFrom(this.api.create(request))
      return 'Repas ajouté'
    })
  }

  async refuse(): Promise<void> {
    await this.run(async () => {
      await firstValueFrom(this.api.refuse(this.meal!.id, this.reason.trim() || null))
      return this.reason.trim() ? 'Repas refusé, Claude lira ta raison' : 'Repas refusé'
    })
  }

  /** « Pas pris » or taken back, at once; what was changed in the window is saved with it. */
  async setSkipped(skipped: boolean): Promise<void> {
    const request = this.dirty() ? mealRequest(this.draft) : null
    if (typeof request === 'string') { this.error.set(request); return }
    await this.run(async () => {
      if (request) await firstValueFrom(this.api.update(this.meal!.id, request))
      await firstValueFrom(this.api.setSkipped(this.meal!.id, skipped))
      return skipped ? 'Repas noté « pas pris »' : 'Repas de nouveau compté comme pris'
    })
  }

  async remove(): Promise<void> {
    await this.run(async () => { await firstValueFrom(this.api.delete(this.meal!.id)); return 'Repas supprimé' })
  }

  private async run(action: () => Promise<string>): Promise<void> {
    this.busy.set(true); this.error.set('')
    try { this.ref.close({ message: await action() }) }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.busy.set(false) }
  }
}
