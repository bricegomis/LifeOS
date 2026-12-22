import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { CheckRowComponent } from '@/app/shared/ui/check-row.component'
import { SetDialogComponent, type SetDialogData, type SetDialogResult } from '@/app/shared/ui/set-dialog.component'
import { RoutinesTodayComponent } from './routines-today.component'
import { SessionEditorComponent, type SessionEditorData } from './session-editor.component'
import {
  celebration, challengePercent, challengeRowLine, quickSetQuantity, entryTime, goalPercent, goalProgressText, integer, jokerLine, longDay, quickSteps,
  sessionCalories, sessionDetails, sessionTitle, shortDay, streakLine, weekRange, decimal, duration,
} from './sport-format'
import { SportsApiService } from './sports-api.service'
import type { ChallengeReportDto, SportOption, SportSessionDto, SportTemplateDto, WeekReportDto } from './sports.models'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { DayService } from '@/app/core/navigation/day.service'

/** Sport home (validated mockups): today's routines and challenges first, then the current week. */
@Component({
  selector: 'app-sport-today-page',
  standalone: true,
  imports: [CheckRowComponent, SkeletonComponent, MatButtonModule, MatIconModule, RouterLink, RoutinesTodayComponent],
  template: `
    <div class="lo-page">
      <header class="lo-page-head">
        <div class="lo-page-title"><h1 class="lo-bar-title">Sport du jour</h1>@if (today()) { <p class="lo-intro">{{ longDay(today()) }}</p> }</div>
        <button mat-flat-button type="button" class="lo-desktop-only" [disabled]="!today()" (click)="openEditor(null)"><mat-icon svgIcon="add" />Ajouter une séance</button>
        <button mat-fab type="button" class="lo-fab lo-phone-only" [disabled]="!today()" (click)="openEditor(null)"
          aria-label="Ajouter une séance" title="Ajouter une séance"><mat-icon svgIcon="add" /></button>
      </header>
      @if (banner()) {
        <div class="celebration" role="status"><mat-icon svgIcon="trophy" /><span>{{ banner() }}</span>
          <button mat-icon-button type="button" aria-label="Fermer le message" (click)="banner.set('')"><mat-icon svgIcon="close" /></button></div>
      }
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if (loading()) { <app-skeleton /> } @else {
        <app-routines-today />
        <section class="sport-section" aria-labelledby="sport-challenges">
          <div class="sport-section-head"><h2 id="sport-challenges">Défis du jour</h2>
            <a mat-button routerLink="/sports/challenges"><mat-icon svgIcon="tune" />Gérer</a></div>
          @if (!challenges().length) {
            <p class="lo-empty">Aucun défi. Ajoute par exemple « 100 pompes par jour » sur la page Défis.</p>
          }
          @if (proposals()) {
            <p class="lo-small">{{ proposals() }} <a routerLink="/sports/standing" [queryParams]="{ vue: 'defis' }">Voir le niveau suivant</a></p>
          }
          @if (challenges().length) {
            <div class="lo-list">
              @for (report of challenges(); track report.challenge.id) {
                <app-check-row [title]="report.challenge.name" [sub]="challengeRowLine(report)" [link]="'/sports/challenges'" tone="sport"
                  [checkable]="false" [indent]="false" [done]="report.reachedToday" [percent]="challengePercent(report)">
                  @if (!report.pausedSince) {
                  <span rowAction class="set-actions">
                    <button mat-flat-button type="button" class="tonal" [disabled]="pending() === report.challenge.id" (click)="add(report, quickSet(report))"
                      [attr.aria-label]="'Ajouter ' + quickSet(report) + ' à ' + report.challenge.name">+{{ quickSet(report) }}</button>
                    <button mat-icon-button type="button" [disabled]="pending() === report.challenge.id" (click)="more(report)"
                      [attr.aria-label]="'Autre série pour « ' + report.challenge.name + ' »'" title="Autre valeur"><mat-icon svgIcon="more_horiz" /></button>
                  </span>
                  }
                </app-check-row>
              }
            </div>
          }
        </section>

        @if (week(); as week) {
          <div class="lo-grid-2">
            <section class="sport-section" aria-labelledby="sport-week">
              <div class="sport-section-head"><h2 id="sport-week">Cette semaine</h2><span class="lo-muted lo-small">{{ weekRange(week.monday, week.sunday) }}</span></div>
              <div class="lo-stats">
                <div class="lo-stat"><div class="lo-stat-label">Calories</div><div class="lo-stat-value">{{ integer(week.calories) }} kcal</div>
                  <div class="lo-stat-note" [class.is-partial]="!week.caloriesComplete">{{ caloriesNote(week) }}</div></div>
                <div class="lo-stat"><div class="lo-stat-label">Séances</div><div class="lo-stat-value">{{ week.sessionCount }}</div>
                  <div class="lo-muted lo-small">{{ duration(week.durationMinutes) }}</div></div>
                <div class="lo-stat"><div class="lo-stat-label">Distance</div><div class="lo-stat-value">{{ decimal(week.distanceKm) }} km</div></div>
              </div>
              @if (week.goals.length) {
                <div class="goal-list">
                  @for (progress of week.goals; track progress.goal.id) {
                    <div class="goal-row">
                      <div class="goal-row-head"><strong>{{ progress.goal.label }}</strong>
                        <span class="value" [class.is-done]="progress.reached">{{ goalProgressText(progress) }}</span></div>
                      <div class="progress progress-thin"><span [style.width.%]="goalPercent(progress)" [class.is-done]="progress.reached"></span></div>
                      <span class="lo-muted lo-small">{{ progress.goal.kindLabel }}{{ progress.reached ? ' · atteint' : '' }}</span>
                    </div>
                  }
                </div>
              } @else {
                <p class="lo-empty">Aucun objectif. Fixe par exemple « 2 footings » ou « 4 séances » par semaine sur la page Objectifs.</p>
              }
            </section>
            <section class="sport-section" aria-labelledby="sport-recent">
              <div class="sport-section-head"><h2 id="sport-recent">Dernières séances</h2>
                <a mat-button routerLink="/sports/sessions"><mat-icon svgIcon="history" />Toutes les séances</a></div>
              @if (recent().length) {
                <div class="session-list">
                  @for (session of recent(); track session.id) {
                    <a class="session-row" [routerLink]="['/sports/session', session.id]">
                      <span class="session-day">{{ shortDay(session.date) }}</span>
                      <span class="session-text"><strong>{{ sessionTitle(session) }}</strong><span class="lo-muted lo-small">{{ sessionDetails(session) }}</span></span>
                      <span class="session-kcal" [class.is-unknown]="session.calories === null">{{ sessionCalories(session) }}</span>
                    </a>
                  }
                </div>
              } @else {
                <p class="lo-empty">Aucune séance ces deux dernières semaines.</p>
              }
            </section>
          </div>
        }
      }
    </div>
  `,
  styleUrl: './sports.css',
})
export class SportTodayPageComponent implements OnInit {
  private readonly api = inject(SportsApiService)
  private readonly dialog = inject(MatDialog)
  readonly loading = signal(true)
  readonly error = signal('')
  readonly banner = signal('')
  readonly today = signal('')
  readonly sports = signal<SportOption[]>([])
  readonly templates = signal<SportTemplateDto[]>([])
  readonly challenges = signal<ChallengeReportDto[]>([])
  readonly proposals = computed(() => {
    const names = this.challenges().filter(report => report.week?.proposedTarget && !report.pausedSince).map(report => report.challenge.name)
    return names.length ? `${names.join(' et ')} : semaine réussie.` : ''
  })
  readonly weeks = signal<WeekReportDto[]>([])
  readonly week = computed(() => this.weeks().at(-1) ?? null)
  readonly recent = computed(() => [...this.weeks()].reverse().flatMap(week => week.sessions).slice(0, 3))
  readonly pending = signal('')

  readonly integer = integer
  readonly decimal = decimal
  readonly duration = duration
  readonly longDay = longDay
  readonly shortDay = shortDay
  readonly weekRange = weekRange
  readonly challengePercent = challengePercent
  readonly challengeRowLine = challengeRowLine
  readonly quickSet = quickSetQuantity
  readonly goalProgressText = goalProgressText
  readonly goalPercent = goalPercent
  readonly sessionTitle = sessionTitle
  readonly sessionDetails = sessionDetails
  readonly sessionCalories = sessionCalories

  constructor() { inject(DayService).onReload(() => this.load()) }

  async ngOnInit(): Promise<void> { await this.load() }

  private async load(): Promise<void> {
    try {
      const [catalog, templates, challenges, weeks] = await Promise.all([
        firstValueFrom(this.api.catalog()), firstValueFrom(this.api.templates()),
        firstValueFrom(this.api.challenges(1)), firstValueFrom(this.api.weeks(2)),
      ])
      this.today.set(catalog.today); this.sports.set(catalog.sports); this.templates.set(templates)
      this.challenges.set(challenges); this.weeks.set(weeks); this.error.set('')
    } catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loading.set(false) }
  }

  entriesLine(report: ChallengeReportDto): string {
    return report.todayEntries.map(entry => `${entryTime(entry.loggedAt)} +${entry.quantity}`).join(' · ')
  }
  caloriesNote(week: WeekReportDto): string {
    if (week.caloriesComplete) return week.sessionCount ? 'Complet' : ''
    const count = week.sessionsWithoutCalories
    return `Partiel : ${count} séance${count > 1 ? 's' : ''} sans calories`
  }

  add(report: ChallengeReportDto, quantity: number): Promise<void> {
    return this.update(report, () => this.api.addEntry(report.challenge.id, quantity))
  }
  /** « ⋯ » of a challenge: another amount, or removing the day's last set. */
  async more(report: ChallengeReportDto): Promise<void> {
    const unit = report.challenge.unit
    const data: SetDialogData = {
      title: report.challenge.name,
      lines: [streakLine(report), ...(report.todayEntries.length ? [this.entriesLine(report)] : []), jokerLine(report)],
      fieldLabel: unit === 'minutes' ? 'Minutes' : 'Répétitions',
      steps: quickSteps(unit, report.todayTarget).map(value => ({ value, label: `+${value}` })), canUndo: report.todayEntries.length > 0,
    }
    const result = await firstValueFrom(this.dialog.open<SetDialogComponent, SetDialogData, SetDialogResult>(SetDialogComponent, {
      data, width: 'min(420px, calc(100vw - 32px))', autoFocus: 'first-tabbable',
    }).afterClosed())
    if (!result) return
    if ('add' in result) await this.add(report, result.add)
    else await this.undo(report)
  }
  undo(report: ChallengeReportDto): Promise<void> {
    const last = report.todayEntries.at(-1)
    return last ? this.update(report, () => this.api.removeEntry(report.challenge.id, last.id), false) : Promise.resolve()
  }

  private async update(report: ChallengeReportDto, call: () => ReturnType<SportsApiService['addEntry']>, celebrate = true): Promise<void> {
    if (this.pending()) return
    this.pending.set(report.challenge.id); this.error.set('')
    try {
      const updated = await firstValueFrom(call())
      this.challenges.update(list => list.map(item => item.challenge.id === updated.challenge.id ? updated : item))
      this.banner.set(celebrate ? celebration(report, updated) : '')
    } catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.pending.set('') }
  }

  async openEditor(session: SportSessionDto | null): Promise<void> {
    const message = await firstValueFrom(openEditor<SessionEditorComponent, SessionEditorData, string>(this.dialog, SessionEditorComponent,
      { session, templates: this.templates(), sports: this.sports(), today: this.today() }).afterClosed())
    if (!message) return
    this.banner.set(message)
    try { this.weeks.set(await firstValueFrom(this.api.weeks(2))) }
    catch (error) { this.error.set(apiErrorMessage(error)) }
  }
}
