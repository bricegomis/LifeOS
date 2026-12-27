import { TextFieldModule } from '@angular/cdk/text-field'
import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatSnackBar } from '@angular/material/snack-bar'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { firstValueFrom, type Observable } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { ConfirmService } from '@/app/shared/ui/confirm'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { SessionEditorComponent, type SessionEditorData } from './session-editor.component'
import {
  type FollowUpResult, type LoadsDialogData, SessionAftermathDialogComponent, SessionLoadsDialogComponent,
} from './session-follow-up-dialogs.component'
import { SessionWodDialogComponent, type WodDialogData } from './session-wod-dialog.component'
import { comparisonText, movementText } from './wod-rules'
import { claudeUrl } from '@/app/shared/assistant-tips/assistant-tips'
import { aftermathMeta, aftermathTitle, lastTimeText, loadText, MAX_SESSION_PHOTOS } from './session-follow-up'
import { SessionPhotoComponent } from './session-photo.component'
import { decimal, duration, integer, longDay, sessionPace, sessionTitle, timeRange, zoneRows } from './sport-format'
import { SportsApiService } from './sports-api.service'
import type { ExerciseDto, SessionPhotoDto, SportOption, SportSessionDto, SportTemplateDto } from './sports.models'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { sportIcon } from '@/app/shared/ui/sport-icons'

/**
 * One session (ADR 0019): the watch's values, heart rate zones, effort and feeling; then its follow-up (ADR 0036): notes,
 * photos, loads and results with the last time, and the « Suites de la séance » sheet. A Garmin sync never changes them.
 */
@Component({
  selector: 'app-sport-session-page',
  standalone: true,
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, RouterLink, SessionPhotoComponent, SkeletonComponent, TextFieldModule],
  template: `
    <div class="lo-page is-narrow">
      <a mat-button class="lo-back" routerLink="/sports/sessions"><mat-icon svgIcon="arrow_back" />Séances</a>
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if (session(); as s) {
        <header class="lo-page-head">
          <div class="head">
            <span class="lo-lead-icon big" aria-hidden="true"><mat-icon [svgIcon]="icon(s.sport)" /></span>
            <div class="lo-page-title">
              <h1>{{ title() }}</h1>
              <span class="lo-muted">{{ longDay(s.date) }}, {{ timeRange(s) }}</span>
              <div class="lo-tags">
                <span class="lo-tag" [class.is-ok]="s.source === 'garmin'"><mat-icon svgIcon="watch" />{{ s.source === 'garmin' ? 'Garmin' : 'Saisie à la main' }}</span>
                @if (s.garminType && s.sportOverridden) { <span class="lo-tag">Type Garmin : {{ s.garminType }}</span> }
              </div>
            </div>
          </div>
          <button mat-flat-button type="button" class="lo-desktop-only" [disabled]="!ready()" (click)="edit()"><mat-icon svgIcon="edit" />Modifier</button>
          <button mat-icon-button type="button" class="lo-phone-only" [disabled]="!ready()" (click)="edit()" aria-label="Modifier la séance" title="Modifier la séance"><mat-icon svgIcon="edit" /></button>
        </header>

        <div class="lo-stats">
          <div class="lo-stat"><div class="lo-stat-label">Durée active</div><div class="lo-stat-value">{{ duration(s.durationMinutes) }}</div></div>
          @if (s.distanceKm !== null) { <div class="lo-stat"><div class="lo-stat-label">Distance</div><div class="lo-stat-value">{{ decimal(s.distanceKm, 2) }} km</div></div> }
          @if (pace()) { <div class="lo-stat"><div class="lo-stat-label">{{ pace().split(' : ')[0] }}</div><div class="lo-stat-value">{{ pace().split(' : ')[1] }}</div></div> }
          @if (s.elevationGainMeters !== null) { <div class="lo-stat"><div class="lo-stat-label">Dénivelé +</div><div class="lo-stat-value">{{ s.elevationGainMeters }} m</div></div> }
          <div class="lo-stat"><div class="lo-stat-label">Calories</div><div class="lo-stat-value">{{ s.calories === null ? '?' : integer(s.calories) + ' kcal' }}</div></div>
          @if (s.averageHeartRate !== null) {
            <div class="lo-stat"><div class="lo-stat-label">FC moyenne</div><div class="lo-stat-value">{{ s.averageHeartRate }} bpm</div>
              @if (s.maxHeartRate !== null) { <div class="lo-help">max {{ s.maxHeartRate }} bpm</div> }</div>
          }
        </div>

        @if (zones().length) {
          <section class="lo-panel" aria-labelledby="zones-title">
            <h2 id="zones-title">Temps par zone de fréquence cardiaque</h2>
            @for (zone of zones(); track zone.label) {
              <div class="zone-row">
                <span class="zone-label">{{ zone.label }}</span>
                <span class="zone-track"><span class="zone-bar" [class]="'zone-bar z' + ($index + 1)" [style.width.%]="zone.percent"></span></span>
                <strong>{{ zone.minutes }} min</strong>
              </div>
            }
          </section>
        }

        <section class="lo-panel" aria-labelledby="feel-title">
          <h2 id="feel-title">Effort et ressenti</h2>
          <div class="lo-stats">
            <div class="lo-stat"><div class="lo-stat-label">Effort perçu</div><div class="lo-stat-value">{{ s.effort === null ? '—' : s.effort + ' / 10' }}</div></div>
            <div class="lo-stat"><div class="lo-stat-label">Sensation</div><div class="lo-stat-value">{{ s.feelLabel ?? '—' }}</div></div>
            @if (s.aerobicTrainingEffect !== null) {
              <div class="lo-stat"><div class="lo-stat-label">Training Effect</div><div class="lo-stat-value">{{ decimal(s.aerobicTrainingEffect) }}</div>
                @if (s.anaerobicTrainingEffect) { <div class="lo-help">anaérobie {{ decimal(s.anaerobicTrainingEffect) }}</div> }</div>
            }
          </div>
          @if (s.source === 'garmin' && s.effort === null) { <p class="lo-help">Non renseignés sur la montre en fin de séance.</p> }
        </section>

        <section class="lo-panel" aria-labelledby="notes-title">
          <div class="lo-panel-head"><h2 id="notes-title">Notes</h2></div>
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Comment s’est passée la séance</mat-label>
            <textarea matInput name="notes" cdkTextareaAutosize cdkAutosizeMinRows="3" maxlength="4000" [ngModel]="notes()" (ngModelChange)="notes.set($event)"
              placeholder="WOD du jour, ressenti, ce qui a coincé"></textarea>
          </mat-form-field>
          @if (notes().trim() !== s.notes) {
            <div class="lo-actions">
              <button mat-button type="button" [disabled]="busy()" (click)="notes.set(s.notes)">Annuler</button>
              <button mat-flat-button type="button" [disabled]="busy()" (click)="saveNotes()">Enregistrer</button>
            </div>
          }
          <p class="lo-help">{{ s.source === 'garmin'
            ? 'Les valeurs viennent de Garmin et suivent ses modifications à chaque synchro ; tes notes, photos, charges, suites, la séance type et un sport changé ici ne sont jamais écrasés. Supprimer l’activité dans Garmin Connect la supprime aussi ici.'
            : 'Si la montre envoie la même séance (même sport, horaires qui se chevauchent), les deux fusionnent : valeurs Garmin, ton suivi gardé.' }}</p>
        </section>

        <section class="lo-panel" aria-labelledby="photos-title">
          <div class="lo-panel-head">
            <h2 id="photos-title">Photos</h2>
            @if ((s.photos ?? []).length < maxPhotos) {
              <button mat-stroked-button type="button" [disabled]="busy()" (click)="picker.click()"><mat-icon svgIcon="add_a_photo" />Ajouter une photo</button>
              <input #picker class="sr-only" type="file" accept="image/jpeg,image/png,image/webp" (change)="addPhoto($event)" />
            }
          </div>
          @if (s.photos?.length) {
            <div class="photos">
              @for (photo of s.photos; track photo.id; let i = $index) {
                <div class="photo">
                  <app-session-photo [sessionId]="s.id" [photoId]="photo.id" [alt]="'Photo ' + (i + 1) + ' de la séance'" />
                  <button mat-icon-button type="button" class="photo-remove" [disabled]="busy()" (click)="removePhoto(photo)" aria-label="Retirer la photo">
                    <mat-icon svgIcon="close" /></button>
                </div>
              }
            </div>
          }
          <p class="lo-help">Le tableau du WOD, un chrono, un selfie après la séance. Les photos restent à toi et ne partent à Claude que quand tu le lui demandes.</p>
        </section>

        @if (s.sport === 'crossfit' || s.wod) {
          <section class="lo-panel" aria-labelledby="wod-title">
            <div class="lo-panel-head">
              <h2 id="wod-title">WOD</h2>
              <button mat-stroked-button type="button" [disabled]="busy()" (click)="editWod()"><mat-icon svgIcon="edit" />{{ s.wod ? 'Modifier' : 'Noter le WOD' }}</button>
            </div>
            @if (s.wod; as wod) {
              <p class="wod-title"><strong>{{ wod.name }}</strong>
                <span class="lo-tag">{{ wod.formatLabel }}</span>
                @if (wod.timeCapMinutes) { <span class="lo-tag">Cap {{ wod.timeCapMinutes }} min</span> }
                @if (wod.movements.length) { <span class="lo-tag" [class.is-ok]="wod.rx" [class.is-warn]="!wod.rx">{{ wod.rx ? 'Rx' : 'Scaled' }}</span> }
              </p>
              @if (wod.scoreLabel) { <p class="wod-score">{{ wod.scoreLabel }}</p> }
              @if (comparison(); as text) { <p class="lo-notice">{{ text }}</p> }
              @if (wod.movements.length) {
                <div class="lo-list">
                  @for (m of wod.movements; track m.id; let i = $index) {
                    <div class="lo-row">
                      <a class="lo-row-main" [routerLink]="['/sports/exercise', m.exerciseId]">
                        <span class="lo-lead-icon" aria-hidden="true">{{ i + 1 }}</span>
                        <span class="lo-row-text">
                          <span class="lo-row-title">{{ m.exerciseName }}@if (m.aliases.length) { <span class="acr"> {{ m.aliases[0] }}</span> }</span>
                          @if (movementText(m)) { <span class="lo-row-sub">{{ movementText(m) }}</span> }
                        </span>
                      </a>
                    </div>
                  }
                </div>
              }
              @if (wod.note) { <p class="lo-muted note">{{ wod.note }}</p> }
              @if (wod.history.length) {
                <h3 class="wod-history">{{ wod.name }}, les fois précédentes</h3>
                <div class="lo-list">
                  @for (h of wod.history; track h.sessionId) {
                    <div class="lo-row">
                      <a class="lo-row-main" [routerLink]="['/sports/session', h.sessionId]">
                        <span class="lo-row-text"><span class="lo-row-title">{{ longDay(h.date) }}</span></span>
                        <span class="lo-tag">{{ h.scoreLabel ?? 'sans score' }} · {{ h.rx ? 'Rx' : 'Scaled' }}</span>
                      </a>
                    </div>
                  }
                </div>
              }
            } @else {
              <p class="lo-muted">Le nom, le format, les mouvements de ta bibliothèque et le score. Envoie la photo du tableau à Claude : il lit le tableau et note le WOD pour toi.</p>
            }
            <a mat-button [href]="boardUrl(s)" target="_blank" rel="noopener"><mat-icon svgIcon="star_shine" />Faire lire le tableau par Claude</a>
          </section>
        }

        <section class="lo-panel" aria-labelledby="loads-title">
          <div class="lo-panel-head">
            <h2 id="loads-title">Charges et résultats</h2>
            <button mat-stroked-button type="button" [disabled]="busy()" (click)="editLoads()"><mat-icon svgIcon="edit" />{{ s.loads?.length ? 'Modifier' : 'Ajouter' }}</button>
          </div>
          @if (s.loads?.length) {
            <div class="lo-list">
              @for (load of s.loads; track load.id) {
                <div class="lo-row">
                  <a class="lo-row-main" [routerLink]="['/sports/exercise', load.exerciseId]">
                    <span class="lo-lead-icon" aria-hidden="true"><mat-icon svgIcon="fitness_center" /></span>
                    <span class="lo-row-text">
                      <span class="lo-row-title">{{ load.exerciseName }}@if (loadText(load)) { <span class="lo-muted"> · {{ loadText(load) }}</span> }</span>
                      @if (lastTimeText(load)) { <span class="lo-row-sub">{{ lastTimeText(load) }}</span> }
                    </span>
                  </a>
                </div>
              }
            </div>
          } @else {
            <p class="lo-muted">Tout est facultatif : note ce dont tu te souviens. Chaque exercice vient de la bibliothèque ; il en manque un ? Claude le crée.</p>
          }
        </section>

        <section class="lo-panel" aria-labelledby="after-title">
          <div class="lo-panel-head">
            <h2 id="after-title">Suites de la séance</h2>
            <button mat-stroked-button type="button" [disabled]="busy()" (click)="editAftermath()"><mat-icon svgIcon="healing" />{{ s.aftermath ? 'Modifier' : 'Noter' }}</button>
          </div>
          @if (s.aftermath; as a) {
            <div class="after">
              <mat-icon svgIcon="healing" aria-hidden="true" />
              <span class="lo-row-text"><span class="lo-row-title">{{ aftermathTitle(a) }}</span><span class="lo-row-sub">{{ aftermathMeta(a) }}</span></span>
            </div>
            <p class="lo-help">Claude s’en souvient pour la prochaine séance de ce type : il la placera loin des séances et des routines qui sollicitent les mêmes zones, et pourra alléger les charges.</p>
          } @else {
            <p class="lo-muted">Rien noté. Si des courbatures ou une gêne suivent cette séance, dis-le à Claude ou note-le ici : une seule fiche par séance, pas de journal.</p>
          }
        </section>
      } @else if (!error()) { <app-skeleton variant="page" /> }
    </div>
  `,
  styleUrl: './sports.css',
  styles: [`
    .head { display: flex; min-width: 0; flex: 1 1 240px; align-items: center; gap: 16px; }
    .lo-lead-icon.big { width: 64px; height: 64px; border-radius: 16px; }
    .lo-lead-icon.big mat-icon { width: 36px; height: 36px; }
    .lo-tag mat-icon { width: 16px; height: 16px; }
    .wod-title { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; margin: 0 0 8px; font: var(--mat-sys-title-medium); }
    .wod-score { font: var(--mat-sys-headline-medium); color: var(--mat-sys-primary); margin: 0 0 8px; }
    .note, .after .lo-row-sub { white-space: pre-line; overflow-wrap: anywhere; }
    .wod-history { font: var(--mat-sys-title-small); margin: 16px 0 4px; }
    .acr { color: var(--mat-sys-primary); font-weight: 500; }
    .photos { display: grid; grid-template-columns: repeat(auto-fill, minmax(160px, 1fr)); gap: 12px; }
    .photo { position: relative; }
    .photo-remove { position: absolute; top: 4px; right: 4px; background: var(--mat-sys-surface-container-lowest); }
    .after { display: flex; align-items: center; gap: 12px; padding: 12px; border-radius: 12px;
      background: var(--mat-sys-error-container); color: var(--mat-sys-on-error-container); }
    .after .lo-row-sub { color: inherit; }
    .zone-row { display: flex; align-items: center; gap: 12px; }
    .zone-label { flex: 0 0 64px; font: var(--mat-sys-label-large); }
    .zone-track { flex: 1 1 auto; height: 14px; overflow: hidden; border-radius: 4px; background: var(--mat-sys-surface-container-high); }
    .zone-bar { display: block; height: 100%; }
    .zone-bar.z1 { background: color-mix(in srgb, var(--mat-sys-primary) 25%, transparent); }
    .zone-bar.z2 { background: color-mix(in srgb, var(--mat-sys-primary) 50%, transparent); }
    .zone-bar.z3 { background: var(--mat-sys-primary); }
    .zone-bar.z4 { background: var(--mat-sys-tertiary); }
    .zone-bar.z5 { background: var(--mat-sys-error); }
    .zone-row strong { flex: 0 0 56px; text-align: right; }
  `],
})
export class SportSessionPageComponent implements OnInit {
  private readonly api = inject(SportsApiService)
  private readonly route = inject(ActivatedRoute)
  private readonly router = inject(Router)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly confirm = inject(ConfirmService)
  readonly session = signal<SportSessionDto | null>(null)
  readonly error = signal('')
  readonly ready = signal(false)
  readonly busy = signal(false)
  readonly notes = signal('')
  readonly maxPhotos = MAX_SESSION_PHOTOS
  readonly loadText = loadText
  readonly lastTimeText = lastTimeText
  readonly aftermathTitle = aftermathTitle
  readonly aftermathMeta = aftermathMeta
  private sports: SportOption[] = []
  private templates: SportTemplateDto[] = []
  private today = ''
  readonly title = computed(() => { const s = this.session(); return s ? sessionTitle(s) : '' })
  readonly pace = computed(() => { const s = this.session(); return s ? sessionPace(s) : '' })
  readonly zones = computed(() => zoneRows(this.session()?.heartRateZoneSeconds ?? null))

  readonly duration = duration
  readonly decimal = decimal
  readonly integer = integer
  readonly longDay = longDay
  readonly timeRange = timeRange

  icon(sport: string): string { return sportIcon(sport) }

  async ngOnInit(): Promise<void> {
    const id = this.route.snapshot.paramMap.get('id') ?? ''
    try {
      const [session, catalog, templates] = await Promise.all([firstValueFrom(this.api.session(id)), firstValueFrom(this.api.catalog()), firstValueFrom(this.api.templates())])
      this.show(session); this.sports = catalog.sports; this.today = catalog.today; this.templates = templates
      this.ready.set(true)
    } catch (error) { this.error.set(apiErrorMessage(error)) }
  }

  async edit(): Promise<void> {
    const session = this.session()
    if (!session) return
    const message = await firstValueFrom(openEditor<SessionEditorComponent, SessionEditorData, string>(this.dialog, SessionEditorComponent,
      { session, templates: this.templates, sports: this.sports, today: this.today }).afterClosed())
    if (!message) return
    this.snack.open(message, undefined, { duration: 4000 })
    if (message === 'Séance supprimée') { await this.router.navigateByUrl('/sports/sessions'); return }
    try { this.show(await firstValueFrom(this.api.session(session.id))) } catch (error) { this.error.set(apiErrorMessage(error)) }
  }

  saveNotes(): Promise<void> {
    const session = this.session()
    return session ? this.act(this.api.setSessionNotes(session.id, this.notes().trim()), 'Notes enregistrées') : Promise.resolve()
  }

  addPhoto(event: Event): void {
    const input = event.target as HTMLInputElement
    const file = input.files?.[0]
    input.value = ''
    const session = this.session()
    if (file && session) void this.act(this.api.addSessionPhoto(session.id, file), 'Photo ajoutée')
  }

  async removePhoto(photo: SessionPhotoDto): Promise<void> {
    const session = this.session()
    if (!session || !await this.confirm.ask({ message: 'Retirer cette photo de la séance ?', confirmLabel: 'Retirer', danger: true })) return
    await this.act(this.api.removeSessionPhoto(session.id, photo.id), 'Photo retirée')
  }

  async editLoads(): Promise<void> {
    const session = this.session()
    if (!session) return
    let exercises: ExerciseDto[], mine: ExerciseDto[]
    try { [exercises, mine] = await Promise.all([firstValueFrom(this.api.exercises(true, true)), firstValueFrom(this.api.exercises(true))]) }
    catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }); return }
    this.follow(await firstValueFrom(openEditor<SessionLoadsDialogComponent, LoadsDialogData, FollowUpResult>(this.dialog, SessionLoadsDialogComponent,
      { session, exercises, mine: new Set(mine.map(exercise => exercise.id)) }).afterClosed()))
  }

  async editWod(): Promise<void> {
    const session = this.session()
    if (!session) return
    let exercises: ExerciseDto[], mine: ExerciseDto[]
    try { [exercises, mine] = await Promise.all([firstValueFrom(this.api.exercises(true, true)), firstValueFrom(this.api.exercises(true))]) }
    catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }); return }
    this.follow(await firstValueFrom(openEditor<SessionWodDialogComponent, WodDialogData, FollowUpResult>(this.dialog, SessionWodDialogComponent,
      { session, exercises, mine: new Set(mine.map(exercise => exercise.id)) }).afterClosed()))
  }

  readonly comparison = computed(() => comparisonText(this.session()?.wod?.comparison ?? null, longDay))
  readonly movementText = movementText
  boardUrl(session: SportSessionDto): string {
    return claudeUrl(`Voici le tableau du WOD de ma séance de CrossFit du ${session.date} (session ${session.id}). Lis la photo de la séance, puis écris le WOD : nom, format, time cap, mouvements de ma bibliothèque avec répétitions et charges, Rx ou scaled.`)
  }

  async editAftermath(): Promise<void> {
    const session = this.session()
    if (!session) return
    this.follow(await firstValueFrom(openEditor<SessionAftermathDialogComponent, SportSessionDto, FollowUpResult>(this.dialog,
      SessionAftermathDialogComponent, session).afterClosed()))
  }

  private follow(result: FollowUpResult | undefined): void {
    if (!result) return
    this.show(result.session)
    this.snack.open(result.message, undefined, { duration: 4000 })
  }

  private async act(call: Observable<SportSessionDto>, message: string): Promise<void> {
    if (this.busy()) return
    this.busy.set(true)
    try { this.show(await firstValueFrom(call)); this.snack.open(message, undefined, { duration: 3000 }) }
    catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }) }
    finally { this.busy.set(false) }
  }

  private show(session: SportSessionDto): void {
    this.session.set(session)
    this.notes.set(session.notes)
  }
}
