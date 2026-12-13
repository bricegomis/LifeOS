import { Component, inject, OnInit, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatAutocompleteModule } from '@angular/material/autocomplete'
import { MatButtonModule } from '@angular/material/button'
import { MatCheckboxModule } from '@angular/material/checkbox'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatSelectModule } from '@angular/material/select'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { PlanningApiService } from './planning-api.service'
import type { ElementKind, LibraryChoice, MealMoment, MealProfile, PlannedMealDto } from './planning.models'
import { type CalendarDay, elementDraft, type ElementDraft, KINDS, mealDraft, mealRequest, minutesOf, momentAt, momentLabel, PLACES, ROLES } from './planner-rules'

export interface MealDialogData {
  meal: PlannedMealDto | null
  date: string
  moment: MealMoment
  days: CalendarDay[]
  profiles: MealProfile[]
  /** Whether the meal can also be dragged (computer). */
  draggable: boolean
}
export interface MealDialogResult { message: string }

/**
 * A meal of the Semainier (ADR 0035): day, start and end, « Rien à prévoir », place, people present, elements (role, library
 * recipe or food, free text or « À choisir », « Déjà prêt ») and a note. A meal Claude proposes is accepted, with the changes
 * made here, refused with an optional reason Claude reads, or left for later.
 */
@Component({
  selector: 'app-meal-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatAutocompleteModule, MatButtonModule, MatCheckboxModule, MatFormFieldModule, MatIconModule,
    MatInputModule, MatSelectModule],
  template: `
    <app-editor-frame [heading]="heading" formId="meal-form" [saveLabel]="saveLabel()" [cancelLabel]="proposed ? 'Plus tard' : 'Annuler'"
      [busy]="busy()" [dirty]="dirty()" [error]="error()" [dangerLabel]="proposed ? 'Refuser' : meal ? 'Supprimer le repas' : ''"
      [dangerIcon]="proposed ? 'close' : 'delete'" (danger)="proposed ? refuse() : remove()">
      <form id="meal-form" class="lo-form" (ngSubmit)="save()">
        @if (proposed) {
          <p class="lo-notice proposal"><mat-icon svgIcon="star_shine" />Proposé par Claude. Accepté, il remplace le repas prévu à ce moment ;
            refusé, le repas prévu reste.</p>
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
            <input matInput name="nothingNote" maxlength="200" placeholder="Ex. au restaurant" [(ngModel)]="draft.nothingNote" />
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

          <div class="lo-field-group">
            <span class="lo-field-label">Éléments</span>
            @for (e of draft.elements; track $index; let i = $index) {
              <div class="element">
                <div class="element-head">
                  <mat-icon [svgIcon]="kindIcon(e.kind)" aria-hidden="true" />
                  <span class="element-kind">{{ kindLabel(e.kind) }}</span>
                  <span class="spacer"></span>
                  <button mat-icon-button type="button" (click)="removeElement(i)" [attr.aria-label]="'Retirer l’élément ' + (i + 1)"><mat-icon svgIcon="delete" /></button>
                </div>
                <div class="lo-form-row">
                  @if (e.kind === 'recipe' || e.kind === 'food') {
                    <mat-form-field appearance="outline" subscriptSizing="dynamic" class="grow">
                      <mat-label>{{ e.kind === 'recipe' ? 'Recette de la bibliothèque' : 'Aliment de la bibliothèque' }}</mat-label>
                      <input matInput [name]="'lib' + i" required [(ngModel)]="e.name" (ngModelChange)="unpick(e)" [matAutocomplete]="lib" />
                      <mat-autocomplete #lib="matAutocomplete" [displayWith]="display" (optionSelected)="pick(e, $event.option.value)">
                        @for (c of choices(e); track c.id) { <mat-option [value]="c">{{ c.name }}</mat-option> }
                      </mat-autocomplete>
                    </mat-form-field>
                  } @else if (e.kind === 'text') {
                    <mat-form-field appearance="outline" subscriptSizing="dynamic" class="grow">
                      <mat-label>Texte</mat-label>
                      <input matInput [name]="'text' + i" required maxlength="200" placeholder="Ex. omelette" [(ngModel)]="e.text" />
                    </mat-form-field>
                  } @else {
                    <mat-form-field appearance="outline" subscriptSizing="dynamic" class="grow">
                      <mat-label>Indication</mat-label>
                      <input matInput [name]="'hint' + i" maxlength="200" placeholder="Ex. un légume du frigo" [(ngModel)]="e.text" />
                    </mat-form-field>
                  }
                  <mat-form-field appearance="outline" subscriptSizing="dynamic" class="role">
                    <mat-label>Rôle</mat-label>
                    <mat-select [name]="'role' + i" [(ngModel)]="e.role" [required]="e.kind === 'choose'">
                      @if (e.kind !== 'choose') { <mat-option value="">Sans rôle</mat-option> }
                      @for (r of roles; track r.id) { <mat-option [value]="r.id">{{ r.label }}</mat-option> }
                    </mat-select>
                  </mat-form-field>
                </div>
                <div class="lo-form-row ready">
                  <button type="button" class="lo-filter-chip" [class.is-on]="e.ready" [attr.aria-pressed]="e.ready" (click)="e.ready = !e.ready">
                    <mat-icon [svgIcon]="e.ready ? 'check' : 'kitchen'" />Déjà prêt</button>
                  @if (e.ready) {
                    <mat-form-field appearance="outline" subscriptSizing="dynamic" class="grow">
                      <mat-label>Précision</mat-label>
                      <input matInput [name]="'ready' + i" maxlength="200" placeholder="Ex. batch du dimanche" [(ngModel)]="e.readyNote" />
                    </mat-form-field>
                  }
                </div>
              </div>
            }
            <div class="lo-chips" role="group" aria-label="Ajouter un élément">
              @for (k of kinds; track k.id) {
                <button type="button" class="lo-filter-chip" (click)="addElement(k.id)"><mat-icon svgIcon="add" />{{ k.label }}</button>
              }
            </div>
          </div>
        }

        <mat-form-field appearance="outline">
          <mat-label>Note</mat-label>
          <input matInput name="note" maxlength="500" placeholder="Ex. les enfants arrivent" [(ngModel)]="draft.note" />
        </mat-form-field>
        @if (proposed) {
          <mat-form-field appearance="outline">
            <mat-label>Raison si tu refuses (facultatif)</mat-label>
            <input matInput name="reason" maxlength="500" placeholder="Claude la lira" [(ngModel)]="reason" />
          </mat-form-field>
        }
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .time { max-width: 130px; }
    .role { max-width: 180px; }
    .grow { flex: 1 1 200px; }
    .element { display: flex; flex-direction: column; gap: 8px; padding: 8px 12px 12px; border-radius: 12px;
      border: 1px solid var(--mat-sys-outline-variant); background: var(--mat-sys-surface-container-low); }
    .element-head { display: flex; align-items: center; gap: 8px; color: var(--mat-sys-on-surface-variant); }
    .element-kind { font-weight: 600; }
    .spacer { flex: 1 1 auto; }
    .ready { align-items: center; }
    .proposal { display: flex; gap: 8px; align-items: center; }
  `],
})
export class MealDialogComponent implements OnInit {
  private readonly api = inject(PlanningApiService)
  private readonly ref = inject<MatDialogRef<MealDialogComponent, MealDialogResult>>(MatDialogRef)
  readonly data = inject<MealDialogData>(MAT_DIALOG_DATA)
  readonly meal = this.data.meal
  readonly proposed = this.meal?.state === 'pending'
  readonly places = PLACES
  readonly roles = ROLES
  readonly kinds = KINDS
  readonly busy = signal(false)
  readonly error = signal('')
  readonly recipes = signal<LibraryChoice[]>([])
  readonly foods = signal<LibraryChoice[]>([])
  readonly draft = mealDraft(this.meal, this.data.date, this.data.moment, this.data.profiles[0]?.id ?? null)
  reason = ''
  private readonly initial = formSnapshot(this.draft)
  readonly heading = this.meal ? (this.proposed ? 'Repas proposé' : 'Repas') : 'Ajouter un repas'

  ngOnInit(): void {
    firstValueFrom(this.api.recipes()).then(list => this.recipes.set(list), () => undefined)
    firstValueFrom(this.api.foods()).then(list => this.foods.set(list), () => undefined)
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
  kindIcon(kind: ElementKind): string { return KINDS.find(k => k.id === kind)!.icon }
  kindLabel(kind: ElementKind): string { return KINDS.find(k => k.id === kind)!.label }
  addElement(kind: ElementKind): void { this.draft.elements.push(elementDraft(kind)) }
  removeElement(index: number): void { this.draft.elements.splice(index, 1) }

  choices(e: ElementDraft): LibraryChoice[] {
    const query = e.name.trim().toLocaleLowerCase('fr')
    const list = e.kind === 'recipe' ? this.recipes() : this.foods()
    return list.filter(c => !query || c.name.toLocaleLowerCase('fr').includes(query)).slice(0, 30)
  }
  readonly display = (value: LibraryChoice | string | null): string => typeof value === 'string' ? value : value?.name ?? ''

  pick(e: ElementDraft, choice: LibraryChoice): void {
    e.name = choice.name
    if (e.kind === 'recipe') e.recipeId = choice.id
    else e.foodId = choice.id
  }
  unpick(e: ElementDraft): void {
    if (typeof e.name !== 'string') return
    if (e.kind === 'recipe') e.recipeId = null
    else e.foodId = null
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
