import { TextFieldModule } from '@angular/cdk/text-field'
import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatSelectModule } from '@angular/material/select'
import { Router } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { formSnapshot, hasChanges } from '@/app/shared/dialog/dialog-guard'
import { ConfirmService } from '@/app/shared/ui/confirm'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { PlanningApiService } from './planning-api.service'
import type { PlannedSessionDto, RoutineChoice, SportChoice, TemplateChoice } from './planning.models'
import { type CalendarDay, calendarDay, clock, minutesOf } from './planner-rules'
import {
  applyKind, applyTemplate, CONTENT_KINDS, type ContentKind, createdByHand, decimalText, doneByLabel, durationChoices, durationText, hasDistance, parisMinutes, plannableSports,
  REMIND_CHOICES, sessionDraft, sessionRequest, STATE_LABELS,
} from './session-rules'

export interface SessionDialogData {
  session: PlannedSessionDto | null
  date: string
  start: number
  duration: number
  days: CalendarDay[]
  sports: SportChoice[]
  templates: TemplateChoice[]
  routines: RoutineChoice[]
  /** « le repas « … » (12:30–13:30) », for the overlap warning; empty when none. */
  overlaps: string
  /** The tasks and other sessions at that time (ADR 0050); empty when none. */
  alsoOverlaps: string
  /** Whether the session can also be dragged (computer). */
  draggable: boolean
}
export interface SessionDialogResult { message: string }

/**
 * A sport session of the Semainier (ADR 0036): day, start, approximate duration, sport, content (a session template or a
 * routine), distance, note and « Me prévenir ». A proposed one is accepted (with the changes made here) or refused with a
 * reason Claude reads; one whose day passed with nothing is marked « Faite » or « Pas faite »; a done one tells what validated
 * it and opens the done session (notes, photos, loads).
 */
@Component({
  selector: 'app-session-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSelectModule, TextFieldModule],
  template: `
    <app-editor-frame [heading]="heading" [formId]="editable ? 'session-form' : ''" [saveLabel]="saveLabel()"
      [cancelLabel]="proposed ? 'Plus tard' : editable ? 'Annuler' : 'Fermer'" [busy]="busy()" [dirty]="dirty()" [error]="error()"
      [dangerLabel]="proposed ? 'Refuser' : session ? 'Supprimer la séance' : ''" [dangerIcon]="proposed ? 'close' : 'delete'"
      (danger)="proposed ? refuse() : remove()">
      <p class="state">{{ stateText }}</p>

      @if (session?.state === 'done') {
        <div class="lo-notice done">
          <mat-icon [svgIcon]="session!.doneBy === 'garmin' ? 'watch' : 'check_circle'" />
          <div class="notice-text">
            <strong>{{ doneTitle }}</strong>
            @if (doneLine) { <span>{{ doneLine }}</span> }
            @if (tookOver) { <span>Prévu : {{ session!.sportLabel }} {{ session!.durationMinutes }} min. La séance faite a pris le dessus.</span> }
            <div class="notice-actions">
              @if (session!.doneSession) {
                <button mat-stroked-button type="button" (click)="openDone()"><mat-icon svgIcon="open_in_new" />Ouvrir la séance : notes, photos, charges</button>
              }
              @if (session!.doneBy === 'hand') { <button mat-button type="button" (click)="clearOutcome()">Annuler « Faite »</button> }
            </div>
          </div>
        </div>
      }
      @if (session?.state === 'notdone') {
        <div class="lo-notice">
          <mat-icon svgIcon="cancel" />
          <div class="notice-text">
            <strong>Pas faite</strong>
            <span>{{ session!.notDoneReason ? 'Raison : ' + session!.notDoneReason : 'Sans raison indiquée.' }}</span>
            <div class="notice-actions">
              <button mat-stroked-button type="button" (click)="markDone()"><mat-icon svgIcon="check" />Finalement faite</button>
              <button mat-button type="button" (click)="clearOutcome()">Remettre à valider</button>
            </div>
          </div>
        </div>
      }
      @if (session?.state === 'tovalidate') {
        <div class="lo-notice validate">
          <mat-icon svgIcon="pending_actions" />
          <div class="notice-text">
            <span>Le jour est passé et aucune séance faite ne correspond{{ session!.routineId ? ' (aucun passage terminé de la routine)' : '' }}.</span>
            <mat-form-field appearance="outline" subscriptSizing="dynamic">
              <mat-label>Si pas faite : pourquoi ? (facultatif, Claude le lira)</mat-label>
              <textarea matInput name="notDoneReason" maxlength="500" placeholder="Ex. trop fatigué, réunion qui a duré" cdkTextareaAutosize cdkAutosizeMinRows="1" cdkAutosizeMaxRows="8"
                [(ngModel)]="reason"></textarea>
            </mat-form-field>
            <div class="notice-actions">
              <button mat-flat-button type="button" (click)="markDone()"><mat-icon svgIcon="check" />Faite</button>
              <button mat-stroked-button type="button" (click)="markNotDone()"><mat-icon svgIcon="close" />Pas faite</button>
            </div>
          </div>
        </div>
      }
      @if (data.overlaps && (!session || session.state === 'planned' || session.state === 'pending')) {
        <p class="lo-notice warn"><mat-icon svgIcon="warning" />Cette séance chevauche {{ data.overlaps }}. Déplace le repas après la séance, jamais avant.</p>
      }
      @if (data.alsoOverlaps && (!session || session.state === 'planned' || session.state === 'pending')) {
        <p class="lo-notice warn"><mat-icon svgIcon="warning" />Cette séance chevauche {{ data.overlaps ? 'aussi ' : '' }}{{ data.alsoOverlaps }}.</p>
      }

      @if (editable) {
        <form id="session-form" class="lo-form" (ngSubmit)="save()">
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
            <mat-form-field appearance="outline" subscriptSizing="dynamic" class="duration">
              <mat-label>Durée (environ)</mat-label>
              <mat-select name="duration" [(ngModel)]="draft.duration">
                @for (d of durations; track d.value) { <mat-option [value]="d.value">{{ d.label }}</mat-option> }
              </mat-select>
            </mat-form-field>
          </div>

          <div class="lo-field-group">
            <span class="lo-field-label">Contenu (facultatif)</span>
            <div class="lo-chips" role="group" aria-label="Contenu">
              @for (k of kinds; track k.id) {
                <button type="button" class="lo-filter-chip" [class.is-on]="draft.kind === k.id" [attr.aria-pressed]="draft.kind === k.id"
                  [disabled]="(k.id === 'template' && !templates.length) || (k.id === 'routine' && !routines.length)"
                  (click)="pickKind(k.id)"><mat-icon [svgIcon]="draft.kind === k.id ? 'check' : k.icon" />{{ k.label }}</button>
              }
            </div>
            @if (draft.kind === 'template') {
              <mat-form-field appearance="outline" subscriptSizing="dynamic">
                <mat-label>Séance type</mat-label>
                <mat-select name="template" required [(ngModel)]="draft.templateId" (ngModelChange)="pickTemplate($event)">
                  @for (t of templates; track t.id) { <mat-option [value]="t.id">{{ t.name }}</mat-option> }
                </mat-select>
              </mat-form-field>
              <span class="lo-help">Sport, durée et distance recopiés de la séance type ; tu peux les changer.</span>
            }
            @if (draft.kind === 'routine') {
              <mat-form-field appearance="outline" subscriptSizing="dynamic">
                <mat-label>Routine</mat-label>
                <mat-select name="routine" required [(ngModel)]="draft.routineId">
                  @for (r of routines; track r.id) { <mat-option [value]="r.id">{{ r.name }}</mat-option> }
                </mat-select>
              </mat-form-field>
              <span class="lo-help">Validée par un passage terminé de la routine ce jour-là, pas par Garmin.</span>
            }
          </div>

          <div class="lo-form-row">
            <mat-form-field appearance="outline" subscriptSizing="dynamic" class="grow">
              <mat-label>Sport</mat-label>
              <mat-select name="sport" required [(ngModel)]="draft.sport">
                @for (s of sports; track s.code) { <mat-option [value]="s.code">{{ s.label }}</mat-option> }
              </mat-select>
            </mat-form-field>
            @if (showDistance()) {
              <mat-form-field appearance="outline" subscriptSizing="dynamic" class="time">
                <mat-label>Distance (km)</mat-label>
                <input matInput name="distance" inputmode="decimal" placeholder="8" [(ngModel)]="draft.distance" />
              </mat-form-field>
            }
          </div>
          @if (showDistance()) { <span class="lo-help">Facultative : Claude l’ajuste pour atteindre ton objectif de volume.</span> }

          <div class="lo-form-row">
            <mat-form-field appearance="outline" subscriptSizing="dynamic" class="grow">
              <mat-label>Note</mat-label>
              <textarea matInput name="note" maxlength="500" placeholder="Facultative" cdkTextareaAutosize cdkAutosizeMinRows="2" cdkAutosizeMaxRows="20"
                [(ngModel)]="draft.note"></textarea>
            </mat-form-field>
            <mat-form-field appearance="outline" subscriptSizing="dynamic" class="remind">
              <mat-label>Me prévenir</mat-label>
              <mat-select name="remind" [(ngModel)]="draft.remind">
                @for (r of reminds; track r.id) { <mat-option [value]="r.id">{{ r.label }}</mat-option> }
              </mat-select>
            </mat-form-field>
          </div>
          @if (data.draggable) { <span class="lo-help">Tu peux aussi glisser la séance dans le semainier, ou ses bords pour la durée.</span> }

          @if (proposed) {
            <mat-form-field appearance="outline">
              <mat-label>Raison si tu refuses (facultatif)</mat-label>
              <textarea matInput name="reason" maxlength="500" placeholder="Claude la lira" cdkTextareaAutosize cdkAutosizeMinRows="1" cdkAutosizeMaxRows="8"
                [(ngModel)]="reason"></textarea>
            </mat-form-field>
          }
        </form>
      }
    </app-editor-frame>
  `,
  styles: [`
    .state { margin: 0; color: var(--mat-sys-on-surface-variant); }
    .time { max-width: 150px; }
    .duration { max-width: 190px; }
    .remind { max-width: 180px; }
    .grow { flex: 1 1 200px; }
    .lo-notice { display: flex; gap: 12px; align-items: flex-start; }
    .lo-notice > mat-icon { flex: none; }
    .notice-text { display: flex; flex-direction: column; gap: 8px; flex: 1 1 auto; min-width: 0; }
    .notice-actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .done { background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); }
    .validate { background: var(--mat-sys-tertiary-container); color: var(--mat-sys-on-tertiary-container); }
    .warn { align-items: center; }
  `],
})
export class SessionDialogComponent {
  private readonly api = inject(PlanningApiService)
  private readonly router = inject(Router)
  private readonly confirm = inject(ConfirmService)
  private readonly ref = inject<MatDialogRef<SessionDialogComponent, SessionDialogResult>>(MatDialogRef)
  readonly data = inject<SessionDialogData>(MAT_DIALOG_DATA)
  readonly session = this.data.session
  readonly proposed = this.session?.state === 'pending'
  /** A done or skipped session is no longer a plan to change: it tells what happened. */
  readonly editable = !this.session || ['planned', 'pending', 'tovalidate'].includes(this.session.state)
  readonly sports = plannableSports(this.data.sports)
  /** The choices, plus the session's own template or routine when it was archived or deleted since. */
  readonly templates: TemplateChoice[] = this.session?.templateId && !this.data.templates.some(t => t.id === this.session!.templateId)
    ? [...this.data.templates, { id: this.session.templateId, name: this.session.templateName ?? 'Séance type retirée', sport: this.session.sport,
      durationMinutes: this.session.durationMinutes, distanceKm: this.session.distanceKm }]
    : this.data.templates
  readonly routines: RoutineChoice[] = this.session?.routineId && !this.data.routines.some(r => r.id === this.session!.routineId)
    ? [...this.data.routines, { id: this.session.routineId, name: this.session.routineName ?? 'Routine supprimée' }]
    : this.data.routines
  readonly kinds = CONTENT_KINDS
  readonly reminds = REMIND_CHOICES
  readonly busy = signal(false)
  readonly error = signal('')
  readonly draft = sessionDraft(this.session, this.data.date, this.data.start, this.data.duration)
  readonly durations = durationChoices(this.draft.duration)
  reason = ''
  private readonly initial = formSnapshot(this.draft)

  readonly heading = this.session
    ? `${this.session.routineName ?? this.session.templateName ?? this.session.sportLabel} · ${calendarDay(this.session.date).label}`
    : 'Ajouter une séance'
  readonly stateText = this.stateTextOf()
  readonly tookOver = this.session?.state === 'done' && !!this.session.doneSession && this.session.doneSession.sport !== this.session.sport
  readonly doneTitle = {
    garmin: 'Validée par Garmin', session: 'Validée par une séance saisie dans Sport', routine: 'Validée par le passage de la routine',
    hand: 'Marquée faite à la main',
  }[this.session?.doneBy ?? 'hand']
  readonly doneLine = this.doneLineOf()

  dirty(): boolean { return hasChanges(this.initial, this.draft) }
  saveLabel(): string { return this.proposed ? (this.dirty() ? 'Accepter avec mes changements' : 'Accepter') : this.session ? 'Enregistrer' : 'Ajouter' }
  showDistance(): boolean { return hasDistance(this.draft, this.data.sports) }
  pickKind(kind: ContentKind): void { applyKind(this.draft, kind, this.templates, this.routines) }
  pickTemplate(id: string): void { const t = this.templates.find(x => x.id === id); if (t) applyTemplate(this.draft, t) }

  async save(): Promise<void> {
    if (this.busy()) return
    const request = sessionRequest(this.draft, this.data.sports)
    if (typeof request === 'string') { this.error.set(request); return }
    await this.run(async () => {
      if (this.proposed) {
        if (this.dirty()) await firstValueFrom(this.api.updateSession(this.session!.id, request))
        await firstValueFrom(this.api.acceptSession(this.session!.id))
        return this.dirty() ? 'Séance modifiée et acceptée' : 'Séance acceptée'
      }
      if (this.session) { await firstValueFrom(this.api.updateSession(this.session.id, request)); return 'Séance enregistrée' }
      await firstValueFrom(this.api.createSession(request))
      return 'Séance ajoutée'
    })
  }

  async refuse(): Promise<void> {
    await this.run(async () => {
      await firstValueFrom(this.api.refuseSession(this.session!.id, this.reason.trim() || null))
      return this.reason.trim() ? 'Séance refusée, Claude lira ta raison' : 'Séance refusée'
    })
  }

  async remove(): Promise<void> {
    await this.run(async () => { await firstValueFrom(this.api.deleteSession(this.session!.id)); return 'Séance supprimée' })
  }

  async markDone(): Promise<void> {
    await this.run(async () => {
      await firstValueFrom(this.api.sessionDone(this.session!.id))
      return this.session!.routineId ? 'Séance marquée faite' : 'Séance marquée faite : elle compte dans tes objectifs'
    })
  }

  async markNotDone(): Promise<void> {
    await this.run(async () => {
      await firstValueFrom(this.api.sessionNotDone(this.session!.id, this.reason.trim() || null))
      return this.reason.trim() ? 'Pas faite, Claude lira ta raison' : 'Séance marquée pas faite'
    })
  }

  /** Forgets « Faite » (and the done session it created, as on the home page) or « Pas faite ». */
  async clearOutcome(): Promise<void> {
    const created = createdByHand(this.session!)
    if (created && !await this.confirm.ask({
      message: 'Annuler « Faite » efface aussi la séance créée dans Sport, avec ses notes, photos et charges.',
      confirmLabel: 'Annuler « Faite »', cancelLabel: 'Garder', danger: true,
    })) return
    await this.run(async () => {
      if (created) await firstValueFrom(this.api.deleteDoneSession(created))
      await firstValueFrom(this.api.clearSessionOutcome(this.session!.id))
      return this.session!.doneBy === 'hand' ? '« Faite » annulée' : 'Séance remise à valider'
    })
  }

  openDone(): void {
    this.ref.close()
    void this.router.navigate(['/sports/session', this.session!.doneSession!.id])
  }

  private stateTextOf(): string {
    const s = this.session
    if (!s) return 'Une séance prévue : Garmin la validera quand elle arrivera.'
    const validatedBy = s.routineId ? 'le passage de la routine la validera.' : 'Garmin la validera quand elle arrivera.'
    switch (s.state) {
      case 'planned': return `Prévue : ${validatedBy}`
      case 'pending': return 'Proposée par Claude : change ce qui ne te va pas, puis accepte ou refuse cette séance.'
      case 'tovalidate': return 'À valider : le jour est passé.'
      default: return `${STATE_LABELS[s.state]} · prévue à ${clock(minutesOf(s.start))} pendant ${durationText(s.durationMinutes)}`
    }
  }

  private doneLineOf(): string {
    const done = this.session?.doneSession
    if (!done) return this.session?.doneBy ? doneByLabel(this.session) : ''
    const bits = [done.sportLabel, clock(parisMinutes(done.startedAt)), `${done.durationMinutes} min`]
    if (done.distanceKm) bits.push(`${decimalText(done.distanceKm)} km`)
    return bits.join(' · ')
  }

  private async run(action: () => Promise<string>): Promise<void> {
    this.busy.set(true); this.error.set('')
    try { this.ref.close({ message: await action() }) }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.busy.set(false) }
  }
}
