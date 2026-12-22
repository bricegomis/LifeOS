import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { RouterLink } from '@angular/router'
import { firstValueFrom, type Observable } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { DayService } from '@/app/core/navigation/day.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { weekLevel } from './challenge-levels'
import { ChallengeDialogComponent, type LibraryDialogResult } from './library-dialogs.component'
import { dayMonth } from './sport-format'
import { SportsApiService } from './sports-api.service'
import type { ChallengeReportDto } from './sports.models'

/** « Défis de la semaine » (ADR 0044): the level of the week of each challenge, the next one to accept, and the pause. */
@Component({
  selector: 'app-sport-standing-challenges',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink, SkeletonComponent],
  template: `
    @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
    @if (loading()) { <app-skeleton variant="page" /> } @else if (!reports().length) {
      <p class="lo-empty">Aucun défi. Ajoute par exemple « 100 pompes par jour » sur la page <a routerLink="/sports/challenges">Défis</a>.</p>
    } @else {
      <section class="pause" [class.is-on]="pausedSince()" aria-label="Pause">
        <div><strong>{{ pausedSince() ? 'Défis en pause depuis le ' + dayMonth(pausedSince()!) : 'Mal quelque part ?' }}</strong>
          <p>{{ pausedSince() ? 'Rien n’est compté ni perdu. Tu reprendras au même niveau, ou un cran en dessous.' : 'Mets tes défis en pause : tes niveaux restent, rien ne casse.' }}</p></div>
        <button mat-stroked-button type="button" [disabled]="busy()" (click)="togglePause()">{{ pausedSince() ? 'Reprendre' : 'Mettre en pause' }}</button>
      </section>
      @for (item of items(); track item.report.challenge.id) {
        <section class="lo-panel" [class.is-paused]="pausedSince()" [attr.aria-label]="item.report.challenge.name">
          @if (item.view; as view) {
            <div class="head"><h2>{{ item.report.challenge.name }}</h2><span class="lo-muted lo-small">{{ view.title }}</span></div>
            <div class="total"><span class="big">{{ view.total }}</span><span class="lo-muted">sur {{ view.target }}</span><strong>{{ view.message }}</strong></div>
            <div class="bar" aria-hidden="true"><span [style.width.%]="view.percent"></span></div>
            <div class="actions">
              @for (step of view.steps; track step.value) {
                <button mat-flat-button type="button" class="tonal" [disabled]="busy() || !!pausedSince()" (click)="add(item.report, step.value)"
                  [attr.aria-label]="'Ajouter ' + step.value + ' à ' + item.report.challenge.name">{{ step.label }}</button>
              }
            </div>
            @if (view.proposal; as proposal) {
              <div class="proposal"><p>{{ proposal.text }}</p>
                <div class="actions">
                  <button mat-flat-button type="button" [disabled]="busy()" (click)="changeLevel(item.report, proposal.target)">{{ proposal.accept }}</button>
                  <button mat-button type="button" [disabled]="busy()" (click)="keep(item.report)">{{ proposal.keep }}</button>
                </div></div>
            }
            @if (view.upcoming) {
              <div class="actions"><span>{{ view.upcoming }}</span>
                <button mat-button type="button" [disabled]="busy()" (click)="changeLevel(item.report, item.report.week!.target)">Annuler</button></div>
            }
            <ul class="levels" aria-label="Niveaux">
              @for (chip of view.chips; track chip.target) {
                <li [class.is-current]="chip.current" [attr.aria-current]="chip.current ? 'step' : null">
                  {{ chip.target }}@if (chip.won) { <mat-icon svgIcon="check" aria-label="gagné" aria-hidden="false" /> }</li>
              }
            </ul>
            <div class="actions">
              @if (view.lower; as lower) { <button mat-button type="button" [disabled]="busy()" (click)="changeLevel(item.report, lower)">Descendre à {{ lower }}</button> }
              <button mat-button type="button" [disabled]="busy()" (click)="edit(item.report)">Modifier les niveaux</button>
            </div>
          } @else {
            <h2>{{ item.report.challenge.name }}</h2>
            <p class="lo-muted">Pas encore de niveaux pour ce défi.</p>
            <div class="actions"><button mat-stroked-button type="button" (click)="edit(item.report)">Ajouter des niveaux</button></div>
          }
        </section>
      }
      <p class="lo-help">Une semaine réussie : l’appli propose le niveau suivant, tu acceptes ou non. Un niveau gagné reste gagné ; une semaine ratée ne remet rien à zéro.</p>
    }
  `,
  styles: [`
    :host { display: flex; flex-direction: column; gap: 20px; }
    p, h2 { margin: 0; }
    a { color: var(--mat-sys-primary); }
    .pause { display: flex; flex-wrap: wrap; align-items: center; gap: 12px 16px; padding: 16px 20px; border-radius: 16px; background: var(--mat-sys-surface-container); }
    .pause.is-on { background: var(--mat-sys-tertiary-container); color: var(--mat-sys-on-tertiary-container); }
    .pause > div { min-width: 0; flex: 1 1 260px; }
    .is-paused .total, .is-paused .bar, .is-paused .levels { opacity: .6; }
    .head { display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between; gap: 4px 16px; }
    .total { display: flex; flex-wrap: wrap; align-items: baseline; gap: 8px; }
    .total strong { margin-left: auto; color: var(--mat-sys-primary); }
    .big { font: var(--mat-sys-display-small); font-weight: 700; }
    .bar { height: 12px; overflow: hidden; border-radius: 6px; background: var(--mat-sys-surface-container-highest); }
    .bar > span { display: block; height: 100%; border-radius: 6px; background: var(--mat-sys-primary); }
    .actions { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
    .proposal { display: flex; flex-direction: column; gap: 12px; padding: 16px; border-radius: 12px; background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    .levels { display: grid; margin: 0; padding: 0; grid-template-columns: repeat(auto-fill, minmax(46px, 1fr)); gap: 6px; list-style: none; }
    .levels li { display: flex; min-height: 36px; align-items: center; justify-content: center; border: 1px solid var(--mat-sys-outline-variant); border-radius: 10px; font-weight: 600; }
    .levels li.is-current { border-color: transparent; background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    .levels mat-icon { flex: none; width: 14px; height: 14px; }
    .tonal { --mat-button-filled-container-color: var(--mat-sys-secondary-container); --mat-button-filled-label-text-color: var(--mat-sys-on-secondary-container); }
  `],
})
export class SportStandingChallengesComponent implements OnInit {
  private readonly api = inject(SportsApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  readonly reports = signal<ChallengeReportDto[]>([])
  readonly items = computed(() => this.reports().map(report => ({ report, view: weekLevel(report) })))
  readonly pausedSince = computed(() => this.reports()[0]?.pausedSince ?? null)
  readonly loading = signal(true)
  readonly busy = signal(false)
  readonly error = signal('')
  readonly dayMonth = dayMonth

  constructor() { inject(DayService).onReload(() => this.load()) }

  async ngOnInit(): Promise<void> { await this.load() }

  private async load(): Promise<void> {
    try { this.reports.set(await firstValueFrom(this.api.challenges(0))); this.error.set('') }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loading.set(false) }
  }

  async add(report: ChallengeReportDto, quantity: number): Promise<void> {
    const updated = await this.change(() => this.api.addEntry(report.challenge.id, quantity))
    const entry = updated?.todayEntries.at(-1)
    if (!updated || !entry) return
    const won = !report.week?.reached && updated.week?.reached
    this.snack.open(`${report.challenge.name} : + ${quantity}${won ? ', semaine réussie !' : ''}`, 'Annuler', { duration: 6000 })
      .onAction().subscribe(() => void this.change(() => this.api.removeEntry(report.challenge.id, entry.id)))
  }
  changeLevel(report: ChallengeReportDto, target: number): Promise<unknown> {
    return this.change(() => this.api.changeChallengeLevel(report.challenge.id, target))
  }
  keep(report: ChallengeReportDto): Promise<unknown> { return this.change(() => this.api.keepChallengeLevel(report.challenge.id)) }

  async togglePause(): Promise<void> {
    const paused = this.pausedSince()
    await this.run(() => paused ? this.api.resumeChallenges() : this.api.pauseChallenges())
    if (!this.error()) await this.load()
  }

  async edit(report: ChallengeReportDto): Promise<void> {
    const result = await firstValueFrom(openEditor<ChallengeDialogComponent, unknown, LibraryDialogResult>(
      this.dialog, ChallengeDialogComponent, report.challenge).afterClosed())
    if (!result) return
    this.snack.open(result.message, undefined, { duration: 4000 })
    await this.load()
  }

  private async change(call: () => Observable<ChallengeReportDto>): Promise<ChallengeReportDto | undefined> {
    const updated = await this.run(call)
    if (updated) this.reports.update(list => list.map(item => item.challenge.id === updated.challenge.id ? updated : item))
    return updated
  }

  /** The call's result; undefined when it failed (the error is shown) or another one is running. */
  private async run<T>(call: () => Observable<T>): Promise<T | undefined> {
    if (this.busy()) return undefined
    this.busy.set(true); this.error.set('')
    try { return await firstValueFrom(call()) }
    catch (error) { this.error.set(apiErrorMessage(error)); return undefined }
    finally { this.busy.set(false) }
  }
}
