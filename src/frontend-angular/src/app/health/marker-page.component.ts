import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { HealthApiService } from './health-api.service'
import type { MarkerDto } from './health.models'
import { MarkerDialogComponent, type MarkerDialogData } from './marker-dialog.component'
import { MarkerLinkDialogComponent, type MarkerLinkDialogData } from './marker-link-dialog.component'
import { dateLabel, dueLabel, frequencyLabel, labOriginLabel, monthLabel, num, rangeBar, rangeLabel, readValueLabel, SOURCE_KINDS, STATUS, targetOriginLabel, TREND } from './marker-rules'
import { MarkerSettingsDialogComponent, type MarkerSettingsDialogData } from './marker-settings-dialog.component'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'

/**
 * One marker (ADR 0018, ADR 0033): last value placed against the lab range and the target (with where each comes from), what
 * it is for and what a low or high value can mean, evolution, details, sources and values as written on the reports. A common
 * marker opens its personal settings and can be followed or not; an own marker is edited and can be linked to the catalogue.
 */
@Component({
  selector: 'app-marker-page',
  standalone: true,
  imports: [SkeletonComponent, MatButtonModule, MatIconModule, RouterLink],
  template: `
    <div class="lo-page detail-page">
      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (marker(); as m) {
        <header class="head">
          <a mat-icon-button class="lo-back-link" routerLink="/health/markers" aria-label="Retour aux marqueurs"><mat-icon svgIcon="arrow_back" /></a>
          <h1 class="lo-bar-title head-title">{{ m.name }}</h1>
          @if (m.kind === 'common') {
            <button mat-icon-button type="button" (click)="settings(m)" aria-label="Mes réglages" title="Mes réglages"><mat-icon svgIcon="tune" /></button>
          } @else {
            <button mat-icon-button type="button" (click)="link(m)" aria-label="Rattacher au catalogue" title="Rattacher au catalogue"><mat-icon svgIcon="link" /></button>
            <button mat-flat-button type="button" class="lo-desktop-only" (click)="edit(m)"><mat-icon svgIcon="edit" />Modifier</button>
            <button mat-icon-button type="button" class="lo-phone-only" (click)="edit(m)" aria-label="Modifier le marqueur" title="Modifier le marqueur"><mat-icon svgIcon="edit" /></button>
          }
        </header>
        <p class="lo-muted">{{ last() ? 'Dernière valeur : ' + read(last()!, m.unit) + ', le ' + date(last()!.day) : 'Jamais mesuré' }}</p>
        @if (m.kind === 'common' && !m.followed) {
          <p class="lo-notice follow">Tu ne suis pas ce marqueur du catalogue : il ne compte pas dans ce qui est à faire.
            <button mat-stroked-button type="button" [disabled]="busy()" (click)="follow(m)"><mat-icon svgIcon="add_task" />Le suivre</button></p>
        }
        @if (m.needsFacts) {
          <p class="lo-notice">Renseigne ton sexe et ta date de naissance dans <a routerLink="/settings/household">Paramètres › Foyer</a> : la plage ou la cible de ce marqueur en dépend.</p>
        }
        <span class="lo-tags">
          @if (m.status) { <span [class]="'lo-tag ' + status[m.status].tag">{{ status[m.status].label }}</span> }
          @if (m.trend) { <span class="lo-tag" [class.is-ok]="m.trend === 'better' || m.trend === 'in_target'" [class.is-off]="m.trend === 'worse'">{{ trend[m.trend] }}</span> }
        </span>
        <p class="lo-notice" [class.is-off]="m.due">{{ due(m) }}. Fréquence : {{ frequency(m.frequencyMonths).toLocaleLowerCase('fr') }}.</p>
        <section class="lo-card range" aria-label="Position de la dernière valeur">
          <div class="bar">
            <span class="track"></span>
            <span class="lab" [style.left.%]="bar().labLeft" [style.width.%]="bar().labWidth"></span>
            <span class="target" [style.left.%]="bar().targetLeft" [style.width.%]="bar().targetWidth"></span>
            @if (bar().value !== null) { <span class="mark" [style.left.%]="bar().value"></span> }
          </div>
          <div class="legend">
            <span><i class="key lab-key"></i>Labo : {{ range(m.labMin, m.labMax, m.unit) }}{{ labOrigin(m) ? ' (' + labOrigin(m) + ')' : '' }}</span>
            <span><i class="key target-key"></i>Cible : {{ range(m.targetMin, m.targetMax, m.unit) }} ({{ targetOrigin(m) }})</span>
          </div>
          @if (lastReportRange(); as r) { <p class="lo-muted small">La dernière valeur a été placée sur la plage de son compte rendu : {{ r }}.</p> }
        </section>
        @if (m.description || m.whenLow || m.whenHigh) {
          <section class="lo-card about" aria-label="À savoir">
            @if (m.description) { <div class="detail"><span class="lo-field-label">À quoi il sert</span><p class="text">{{ m.description }}</p></div> }
            @if (m.whenLow) { <div class="detail" [class.is-now]="m.status === 'below_lab'"><span class="lo-field-label">Si trop bas</span><p class="text">{{ m.whenLow }}</p></div> }
            @if (m.whenHigh) { <div class="detail" [class.is-now]="m.status === 'above_lab'"><span class="lo-field-label">Si trop haut</span><p class="text">{{ m.whenHigh }}</p></div> }
            <p class="lo-muted note">Informatif, ne remplace pas l’avis d’un médecin.</p>
          </section>
        }
        @if (m.values.length) {
          <section class="lo-section" aria-labelledby="evolution">
            <h2 id="evolution">Évolution</h2>
            <div class="lo-card chart" role="img" [attr.aria-label]="'Valeurs de ' + m.name + ' dans le temps'">
              @for (v of charted(); track v.analysisId) {
                <div class="col"><span class="col-value">{{ num(v.value!) }}</span>
                  <span class="col-bar" [attr.data-status]="v.status" [style.height.px]="height(v.value!)"></span>
                  <span class="lo-muted col-label">{{ month(v.day) }}</span></div>
              }
            </div>
          </section>
        }
        <section class="lo-card details" aria-label="Détails">
          <div class="detail"><span class="lo-field-label">Unité</span><span>{{ m.unit }}{{ m.units.length > 1 ? ' (aussi acceptées : ' + m.units.slice(1).join(', ') + ')' : '' }}</span></div>
          @if (m.aliases.length) { <div class="detail"><span class="lo-field-label">Autres noms</span><span>{{ m.aliases.join(', ') }}</span></div> }
          <div class="detail"><span class="lo-field-label">Fréquence</span><span>{{ frequency(m.frequencyMonths) }}{{ m.personalFrequencyMonths !== null ? ' (ton réglage)' : m.kind === 'common' ? ' (catalogue)' : '' }}</span></div>
          <div class="detail"><span class="lo-field-label">Bilans</span><span>{{ m.panels.join(', ') || 'Aucun' }}</span></div>
          <div class="detail"><span class="lo-field-label">Origine</span><span>{{ m.kind === 'common' ? 'Catalogue commun' + (m.reviewedOn ? ', fiche revue le ' + date(m.reviewedOn) : ', fiche pas encore revue') : 'Ta fiche' }}</span></div>
        </section>
        @if (m.sources.length) {
          <section class="lo-section" aria-labelledby="sources"><h2 id="sources">Sources</h2>
            <div class="lo-card">
              @for (s of m.sources; track s.title) {
                <div class="detail"><span class="lo-field-label">{{ kinds[s.kind] ?? s.kind }}{{ s.supports.length ? ' · ' + s.supports.join(', ') : '' }}</span>
                  @if (s.url) { <a [href]="s.url" target="_blank" rel="noopener">{{ s.title }}</a> } @else { <span>{{ s.title }}</span> }
                  @if (s.note) { <span class="lo-muted">{{ s.note }}</span> }</div>
              }
            </div></section>
        }
        @if (m.values.length) {
          <section class="lo-section" aria-labelledby="values"><h2 id="values">Valeurs</h2>
            <div class="lo-card">
              @for (v of reversed(); track v.analysisId) {
                <a class="row" [routerLink]="['/health/analysis', v.analysisId]"><span>{{ date(v.day) }}</span>
                  <span class="row-end"><strong>{{ read(v, m.unit) }}</strong>
                    @if (v.labOrigin === 'report') { <span class="lo-muted">labo {{ range(v.labMin, v.labMax, v.rawUnit) }}</span> }
                    @if (v.status) { <span [class]="'lo-tag ' + status[v.status].tag">{{ status[v.status].label }}</span> }</span></a>
              }
            </div></section>
        }
      } @else if (!error()) { <app-skeleton variant="page" /> }
    </div>
  `,
  styles: [`
    .detail-page { max-width: 880px; }
    .head { display: flex; align-items: center; gap: 8px; }
    .head-title { flex: 1 1 auto; margin: 0; }
    .range { display: flex; flex-direction: column; gap: 10px; padding: 16px; }
    .bar { position: relative; height: 28px; }
    .track { position: absolute; left: 0; right: 0; top: 10px; height: 8px; border-radius: 4px; background: var(--mat-sys-error-container); }
    .lab { position: absolute; top: 10px; height: 8px; background: var(--mat-sys-surface-container-highest); }
    .target { position: absolute; top: 6px; height: 16px; border-radius: 4px; background: var(--mat-sys-primary-container); }
    .mark { position: absolute; top: 0; width: 4px; height: 28px; margin-left: -2px; border-radius: 2px; background: var(--mat-sys-on-surface); }
    .legend { display: flex; flex-wrap: wrap; gap: 12px; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
    .key { display: inline-block; width: 12px; height: 12px; margin-right: 6px; border-radius: 3px; vertical-align: -2px; }
    .lab-key { background: var(--mat-sys-surface-container-highest); }
    .target-key { background: var(--mat-sys-primary-container); }
    .chart { display: flex; align-items: flex-end; gap: 8px; height: 160px; padding: 12px 12px 0; overflow-x: auto; }
    .col { display: flex; min-width: 40px; flex: 1 1 0; flex-direction: column; align-items: center; justify-content: flex-end; gap: 4px; height: 100%; }
    .col-value { font: var(--mat-sys-label-medium); }
    .col-bar { width: 100%; max-width: 48px; border-radius: 6px 6px 0 0; background: var(--mat-sys-tertiary); }
    .col-bar[data-status='in_target'] { background: var(--mat-sys-primary); }
    .col-bar[data-status='below_lab'], .col-bar[data-status='above_lab'] { background: var(--mat-sys-error); }
    .col-label { padding-bottom: 6px; white-space: nowrap; }
    .details, .about { display: flex; flex-direction: column; }
    .text { margin: 4px 0 0; white-space: pre-line; }
    .is-now { border-left: 4px solid var(--mat-sys-error); }
    .note { margin: 0; padding: 8px 16px 12px; font: var(--mat-sys-body-small); }
    .detail { display: flex; flex-direction: column; padding: 12px 16px; }
    .detail + .detail { border-top: 1px solid var(--mat-sys-outline-variant); }
    .row { display: flex; align-items: center; justify-content: space-between; gap: 12px; padding: 10px 16px; color: inherit; text-decoration: none; }
    .row + .row { border-top: 1px solid var(--mat-sys-outline-variant); }
    .row-end { display: flex; flex-wrap: wrap; align-items: center; justify-content: flex-end; gap: 8px; }
    .follow { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
    .small { margin: 0; font: var(--mat-sys-body-small); }
  `],
})
export class MarkerPageComponent implements OnInit {
  private readonly api = inject(HealthApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id') ?? ''
  readonly marker = signal<MarkerDto | null>(null)
  readonly error = signal('')
  readonly busy = signal(false)
  readonly status = STATUS
  readonly trend = TREND
  readonly read = readValueLabel
  readonly labOrigin = labOriginLabel
  readonly targetOrigin = targetOriginLabel
  readonly kinds = SOURCE_KINDS
  readonly date = dateLabel
  readonly month = monthLabel
  readonly range = rangeLabel
  readonly frequency = frequencyLabel
  readonly due = dueLabel
  readonly num = num
  readonly last = computed(() => this.marker()?.values.at(-1) ?? null)
  readonly reversed = computed(() => [...(this.marker()?.values ?? [])].reverse())
  readonly charted = computed(() => (this.marker()?.values ?? []).filter(v => v.value !== null))
  readonly lastReportRange = computed(() => {
    const l = this.last()
    return l?.labOrigin === 'report' ? rangeLabel(l.labMin, l.labMax, l.rawUnit) : null
  })
  readonly bar = computed(() => this.marker() ? rangeBar(this.marker()!) : { labLeft: 0, labWidth: 0, targetLeft: 0, targetWidth: 0, value: null })

  async ngOnInit(): Promise<void> { await this.load() }

  height(value: number): number {
    const m = this.marker()
    const max = Math.max(...this.charted().map(v => v.value!), m?.targetMax ?? 0) || 1
    return Math.max(6, Math.round(value / max * 100))
  }

  async edit(m: MarkerDto): Promise<void> {
    const panels = (await firstValueFrom(this.api.markers(true)).catch(() => null))?.panels ?? m.panels
    const message = await firstValueFrom(openEditor<MarkerDialogComponent, MarkerDialogData, string>(this.dialog, MarkerDialogComponent, { marker: m, panels }).afterClosed())
    if (!message) return
    this.snack.open(message, undefined, { duration: 4000 })
    await this.load()
  }

  async settings(m: MarkerDto): Promise<void> {
    const message = await firstValueFrom(openEditor<MarkerSettingsDialogComponent, MarkerSettingsDialogData, string>(this.dialog, MarkerSettingsDialogComponent, { marker: m }).afterClosed())
    if (!message) return
    this.snack.open(message, undefined, { duration: 4000 })
    await this.load()
  }

  async follow(m: MarkerDto): Promise<void> {
    if (this.busy()) return
    this.busy.set(true)
    try { this.marker.set(await firstValueFrom(this.api.followMarker(m.id, true))); this.snack.open('Marqueur suivi', undefined, { duration: 4000 }) }
    catch (error) { this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 }) }
    finally { this.busy.set(false) }
  }

  /** Links this own marker to a catalogue entry, then opens the common marker it became. */
  async link(m: MarkerDto): Promise<void> {
    const list = await firstValueFrom(this.api.markers(true)).catch(() => null)
    const common = (list?.markers ?? []).filter(x => x.kind === 'common')
    const id = await firstValueFrom(openEditor<MarkerLinkDialogComponent, MarkerLinkDialogData, string>(this.dialog, MarkerLinkDialogComponent, { marker: m, common }).afterClosed())
    if (!id) return
    this.snack.open('Marqueur rattaché au catalogue', undefined, { duration: 4000 })
    await this.router.navigate(['/health/marker', id], { replaceUrl: true })
    this.marker.set(await firstValueFrom(this.api.marker(id)))
  }

  private async load(): Promise<void> {
    try { this.marker.set(await firstValueFrom(this.api.marker(this.id))); this.error.set('') }
    catch (error) { this.error.set(apiErrorMessage(error)) }
  }
}
