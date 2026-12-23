import { TextFieldModule } from '@angular/cdk/text-field'
import { AfterViewInit, Component, ElementRef, inject, OnDestroy, OnInit, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { isOffline, OfflineService } from '@/app/core/offline/offline.service'
import { UsagesService } from '@/app/core/usages/usages.service'
import { captureKinds, parisTime, QUICK_WHENS, quickDueOn, quickNoteRequest, quickTodoRequest, type CaptureKind, type QuickWhen } from './quick-capture'

/** kind: what the sheet opens on, when that usage is on. */
export interface QuickCaptureData { today: string, kind: CaptureKind }
/** saved: what was added (for the snack bar), with the page to open; details: open the full window of that kind. */
export type QuickCaptureResult = { saved: string, link?: string } | { details: 'todo', title: string, dueOn: string | null } | { details: 'symptom' }

interface SymptomType { id: string, name: string, isArchived: boolean }

/** What was typed and not sent, given back when the sheet opens again: a tap beside it loses nothing. */
let unsent = { text: '', title: '' }

/**
 * Quick capture (ADR 0023, ADR 0046): a note for « À trier », a todo (title and when) or a symptom (type and intensity,
 * now), through the Notes, Tasks and Health endpoints. Without network the note waits on the device. « Détails… » hands over
 * to the full window. Shown as a bottom sheet on the phone and a small window on the computer by `QuickCaptureService`.
 */
@Component({
  selector: 'app-quick-capture',
  standalone: true,
  imports: [FormsModule, TextFieldModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <form class="capture" (ngSubmit)="save()">
      <h2 class="title">Noter</h2>
      @if (kinds.length > 1) {
      <div class="lo-chips" role="group" aria-label="Que noter ?">
        @for (k of kinds; track k.kind) {
          <button type="button" class="lo-chip" [class.is-on]="kind() === k.kind" [attr.aria-pressed]="kind() === k.kind" (click)="pick(k.kind)">{{ k.label }}</button>
        }
      </div>
      }
      @if (kind() === 'note') {
        <mat-form-field appearance="outline" subscriptSizing="dynamic">
          <mat-label>Ta note</mat-label>
          <textarea matInput name="text" cdkTextareaAutosize cdkAutosizeMinRows="4" cdkAutosizeMaxRows="12" placeholder="Écris, ou colle un lien"
            [ngModel]="text()" (ngModelChange)="text.set($event)" (keydown.control.enter)="save()" (keydown.meta.enter)="save()"></textarea>
        </mat-form-field>
        <mat-form-field appearance="outline" subscriptSizing="dynamic">
          <mat-label>Titre (facultatif)</mat-label>
          <input matInput name="noteTitle" maxlength="200" autocomplete="off" [ngModel]="noteTitle()" (ngModelChange)="noteTitle.set($event)" />
        </mat-form-field>
      } @else if (kind() === 'todo') {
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
        @if (kind() === 'note') { <span class="lo-muted where">Rangée dans « À trier »</span> }
        @else { <button mat-button type="button" (click)="details()">Détails…</button> }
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
    .actions { display: flex; align-items: center; justify-content: flex-end; gap: 8px; }
    .where { margin-right: auto; }
  `],
})
export class QuickCaptureComponent implements OnInit, AfterViewInit, OnDestroy {
  private readonly api = inject(LifeosApiService)
  private readonly offline = inject(OfflineService)
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement
  /** A switched-off usage (ADR 0044) cannot be noted. */
  readonly kinds = captureKinds(inject(UsagesService).off())
  /** Set by the host: the day, what to open on, and how to close the sheet or window. */
  data: QuickCaptureData = { today: '', kind: 'note' }
  close: (result?: QuickCaptureResult) => void = () => undefined

  readonly whens = QUICK_WHENS
  readonly levels = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10]
  readonly kind = signal<CaptureKind>('todo')
  readonly text = signal(unsent.text)
  readonly noteTitle = signal(unsent.title)
  private readonly noteId = crypto.randomUUID()
  private sent = false
  readonly title = signal('')
  readonly when = signal<QuickWhen>('today')
  readonly types = signal<SymptomType[]>([])
  readonly typeId = signal('')
  readonly intensity = signal(3)
  readonly busy = signal(false)
  readonly error = signal('')

  ngOnInit(): void { this.pick(this.kinds.some(k => k.kind === this.data.kind) ? this.data.kind : this.kinds[0]?.kind ?? 'todo') }

  /** The keyboard opens at once: the phone only allows it while the tap is being handled. */
  ngAfterViewInit(): void { this.element.querySelector<HTMLElement>('textarea, input')?.focus() }

  ngOnDestroy(): void { unsent = this.sent ? { text: '', title: '' } : { text: this.text(), title: this.noteTitle() } }

  pick(kind: CaptureKind): void {
    this.error.set('')
    if (kind === 'symptom') void this.pickSymptom()
    else this.kind.set(kind)
  }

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
    if (this.kind() === 'note') await this.saveNote()
    else if (this.kind() === 'todo') {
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

  private async saveNote(): Promise<void> {
    const request = quickNoteRequest(this.text(), this.noteTitle(), this.noteId)
    if (typeof request === 'string') { this.error.set(request); return }
    this.busy.set(true)
    try {
      await firstValueFrom(this.api.post('/notes/pages', request))
      this.sent = true
      this.close({ saved: 'Note ajoutée dans « À trier »', link: `/notes/page/${request.id}` })
    } catch (error) {
      const label = `Note « ${(request.title ?? request.content).slice(0, 40)} »`
      if (isOffline(error) && this.offline.enqueue({ path: '/notes/pages', body: request, itemKey: `note-${request.id}`, done: true, label })) {
        this.sent = true
        this.close({ saved: 'Hors ligne : ta note partira au retour du réseau' })
      } else this.error.set(isOffline(error) ? 'Pas de réseau, et l’appareil ne peut pas garder ta note. Réessaie dans un instant.' : apiErrorMessage(error))
    } finally { this.busy.set(false) }
  }

  private async send(call: () => ReturnType<LifeosApiService['post']>, message: string): Promise<void> {
    this.busy.set(true)
    try {
      await firstValueFrom(call())
      this.close({ saved: message })
    } catch (error) { this.error.set(apiErrorMessage(error)) } finally { this.busy.set(false) }
  }
}
