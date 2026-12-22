import { Component, inject, OnInit, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { UsagesService } from '@/app/core/usages/usages.service'
import { parisTime, QUICK_WHENS, quickDueOn, quickTodoRequest, type QuickWhen } from './quick-capture'

export interface QuickCaptureData { today: string }
/** saved: what was added (for the snack bar); details: open the full window of that kind. */
export type QuickCaptureResult = { saved: string } | { details: 'todo', title: string, dueOn: string | null } | { details: 'symptom' }

interface SymptomType { id: string, name: string, isArchived: boolean }

/**
 * Quick capture of the home page (ADR 0023): a todo (title and when) or a symptom (type and intensity,
 * now), through the Tasks and Health endpoints. « Détails… » hands over to the full window. Shown as a
 * bottom sheet on the phone and a small window on the computer; the host passes its close function.
 */
@Component({
  selector: 'app-quick-capture',
  standalone: true,
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <form class="capture" (ngSubmit)="save()">
      <h2 class="title">Noter</h2>
      @if (tasksOn && healthOn) {
      <div class="lo-chips" role="group" aria-label="Que noter ?">
        <button type="button" class="lo-chip" [class.is-on]="kind() === 'todo'" [attr.aria-pressed]="kind() === 'todo'" (click)="kind.set('todo')">Todo</button>
        <button type="button" class="lo-chip" [class.is-on]="kind() === 'symptom'" [attr.aria-pressed]="kind() === 'symptom'" (click)="pickSymptom()">Symptôme</button>
      </div>
      }
      @if (kind() === 'todo') {
        <mat-form-field appearance="outline" subscriptSizing="dynamic">
          <mat-label>Todo</mat-label>
          <input matInput name="title" maxlength="200" autocomplete="off" placeholder="Ex. Rappeler le garage"
            [ngModel]="title()" (ngModelChange)="title.set($event)" />
        </mat-form-field>
        <div class="lo-chips" role="group" aria-label="Quand ?">
          @for (w of whens; track w.value) {
            <button type="button" class="lo-chip" [class.is-on]="when() === w.value" [attr.aria-pressed]="when() === w.value" (click)="when.set(w.value)">{{ w.label }}</button>
          }
        </div>
      } @else {
        @if (types().length) {
          <div class="lo-chips" role="group" aria-label="Symptôme">
            @for (t of types(); track t.id) {
              <button type="button" class="lo-chip" [class.is-on]="typeId() === t.id" [attr.aria-pressed]="typeId() === t.id" (click)="typeId.set(t.id)">{{ t.name }}</button>
            }
          </div>
          <span class="lo-field-label">Intensité, maintenant</span>
          <div class="intensity" role="group" aria-label="Intensité de 1 à 10">
            @for (n of levels; track n) {
              <button type="button" class="lo-chip" [class.is-on]="intensity() === n" [attr.aria-pressed]="intensity() === n" (click)="intensity.set(n)">{{ n }}</button>
            }
          </div>
        } @else if (!error()) {
          <p class="lo-muted" role="status">Chargement des symptômes…</p>
        }
      }
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      <div class="actions">
        <button mat-button type="button" (click)="details()">Détails…</button>
        <button mat-flat-button type="submit" [disabled]="busy()">Ajouter</button>
      </div>
    </form>
  `,
  styles: [`
    .capture { display: flex; flex-direction: column; gap: 12px; padding: 8px 0 calc(8px + env(safe-area-inset-bottom)); }
    .title { margin: 0; font: var(--mat-sys-title-medium); font-weight: 600; }
    /* In the computer's window: the dialog's own padding. */
    :host-context(.mat-mdc-dialog-container) .capture { padding: 24px; }
    .intensity { display: grid; grid-template-columns: repeat(10, minmax(0, 1fr)); gap: 4px; }
    .intensity .lo-chip { justify-content: center; padding: 0; }
    .actions { display: flex; justify-content: flex-end; gap: 8px; }
  `],
})
export class QuickCaptureComponent implements OnInit {
  private readonly api = inject(LifeosApiService)
  private readonly usages = inject(UsagesService)
  /** A switched-off usage (ADR 0043) cannot be noted. */
  readonly tasksOn = !this.usages.off().has('tasks')
  readonly healthOn = !this.usages.off().has('health')
  /** Set by the host: the day of the home page and how to close the sheet or window. */
  data: QuickCaptureData = { today: '' }
  close: (result?: QuickCaptureResult) => void = () => undefined

  readonly whens = QUICK_WHENS
  readonly levels = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10]
  readonly kind = signal<'todo' | 'symptom'>('todo')
  readonly title = signal('')
  readonly when = signal<QuickWhen>('today')
  readonly types = signal<SymptomType[]>([])
  readonly typeId = signal('')
  readonly intensity = signal(3)
  readonly busy = signal(false)
  readonly error = signal('')

  ngOnInit(): void { if (!this.tasksOn) void this.pickSymptom() }

  async pickSymptom(): Promise<void> {
    this.kind.set('symptom')
    this.error.set('')
    if (this.types().length) return
    try {
      const journal = await firstValueFrom(this.api.get<{ types: SymptomType[] }>('/health/symptoms', { days: 1 }))
      const active = journal.types.filter(t => !t.isArchived)
      this.types.set(active)
      this.typeId.set(active[0]?.id ?? '')
      if (!active.length) this.error.set('Aucun symptôme dans ta liste : ajoute-les dans Santé · Symptômes.')
    } catch (error) { this.error.set(apiErrorMessage(error)) }
  }

  details(): void {
    if (this.kind() === 'symptom') { this.close({ details: 'symptom' }); return }
    this.close({ details: 'todo', title: this.title().trim(), dueOn: quickDueOn(this.when(), this.data.today) })
  }

  async save(): Promise<void> {
    if (this.busy()) return
    this.error.set('')
    if (this.kind() === 'todo') {
      const request = quickTodoRequest(this.title(), this.when(), this.data.today)
      if (typeof request === 'string') { this.error.set(request); return }
      await this.send(() => this.api.post('/tasks/todos', request), `Todo « ${request.title} » ajouté`)
    } else {
      const type = this.types().find(t => t.id === this.typeId())
      if (!type) { this.error.set('Choisis un symptôme.'); return }
      const request = { symptomTypeId: type.id, day: null, time: parisTime(new Date()), intensity: this.intensity(), note: null }
      await this.send(() => this.api.post('/health/symptoms/entries', request), `${type.name} noté (${this.intensity()}/10)`)
    }
  }

  private async send(call: () => ReturnType<LifeosApiService['post']>, message: string): Promise<void> {
    this.busy.set(true)
    try {
      await firstValueFrom(call())
      this.close({ saved: message })
    } catch (error) { this.error.set(apiErrorMessage(error)) } finally { this.busy.set(false) }
  }
}
