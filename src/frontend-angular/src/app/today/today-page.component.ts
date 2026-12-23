import { NgTemplateOutlet } from '@angular/common'
import { BreakpointObserver } from '@angular/cdk/layout'
import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { toSignal } from '@angular/core/rxjs-interop'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { RouterLink } from '@angular/router'
import { firstValueFrom, map } from 'rxjs'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { DayService } from '@/app/core/navigation/day.service'
import { dayTitle } from '@/app/core/paris-day'
import { UsagesService } from '@/app/core/usages/usages.service'
import { HANDSET_QUERY, isHandset } from '@/app/shared/ui/breakpoints'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { DayCardComponent } from './day-card.component'
import { MoveCardComponent } from './move-card.component'
import { NextMealComponent } from './next-meal.component'
import { ProgressRingComponent } from './progress-ring.component'
import { SupplementsCardComponent } from './supplements-card.component'
import { TasksCardComponent } from './tasks-card.component'
import { goalAmount, nightText, type TodayGoal, type TodayNight } from './today-rules'
import { TodayStore } from './today.store'

interface TodayWellness extends TodayNight { date: string }
interface TodayWeek { goals: TodayGoal[] }
interface TodayGarmin { state: string, stateLabel: string, waitsForCode: boolean }

/**
 * The home page (ADR 0021), the same on the phone and the computer: the day in one line, the next meal, then one card per kind of
 * thing — what is late, what to do, sport, supplements, the week's goals — and what is already done, folded. The computer shows them
 * in two columns. It reads and ticks through the modules' published endpoints (`TodayStore`).
 */
@Component({
  selector: 'app-today-page',
  standalone: true,
  imports: [
    DayCardComponent, MatButtonModule, MatIconModule, MoveCardComponent, NextMealComponent, NgTemplateOutlet, ProgressRingComponent, RouterLink, SkeletonComponent,
    SupplementsCardComponent, TasksCardComponent,
  ],
  providers: [TodayStore],
  template: `
    <div class="lo-page is-wide day">
      <header>
        <h1 class="lo-bar-title">{{ date() }}</h1>
        <div class="summary">
          @if (store.loaded()) {
            <app-progress-ring class="day-ring" [percent]="store.summary().percent" [stroke]="12" />
            <span class="left" role="status">{{ store.summary().text }}</span>
          } @else { <span class="left"></span> }
          @if (night(); as n) {
            <a class="night" routerLink="/health/sleep" [attr.aria-label]="n.full"><mat-icon svgIcon="bedtime" />{{ n.short }}</a>
          }
        </div>
      </header>
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if (garminWarning(); as warning) {
        <p class="lo-notice warn" role="status"><mat-icon svgIcon="mark_email_unread" /><span>{{ warning }}</span>
          <a mat-flat-button routerLink="/sports/garmin">{{ garmin()?.waitsForCode ? 'Saisir le code' : 'Voir' }}</a></p>
      }

      @if (handset()) {
        <app-next-meal />
        @if (store.loaded()) {
          <ng-container [ngTemplateOutlet]="late" /><ng-container [ngTemplateOutlet]="todo" /><ng-container [ngTemplateOutlet]="move" />
          <ng-container [ngTemplateOutlet]="supplements" /><ng-container [ngTemplateOutlet]="goals" /><ng-container [ngTemplateOutlet]="done" />
        } @else { <app-skeleton [rows]="5" /> }
      } @else {
        <div class="columns">
          <div class="column">
            @if (store.loaded()) {
              <ng-container [ngTemplateOutlet]="late" /><ng-container [ngTemplateOutlet]="todo" />
              <ng-container [ngTemplateOutlet]="supplements" /><ng-container [ngTemplateOutlet]="done" />
            } @else { <app-skeleton [rows]="5" /> }
          </div>
          <div class="column">
            <app-next-meal />
            @if (store.loaded()) { <ng-container [ngTemplateOutlet]="move" /><ng-container [ngTemplateOutlet]="goals" /> }
          </div>
        </div>
      }

      <ng-template #late>@if (cards().validate.length || cards().late.length) { <app-tasks-card [late]="true" /> }</ng-template>
      <ng-template #todo>@if (hasTodo()) { <app-tasks-card /> }</ng-template>
      <ng-template #move>
        @if (cards().sessions.length || cards().sportRoutines.length || cards().challenges.length) { <app-move-card /> }
      </ng-template>
      <ng-template #supplements>@if (cards().supplements.length) { <app-supplements-card /> }</ng-template>

      <ng-template #goals>
        @if (week()?.goals?.length) {
          <app-day-card heading="Ma semaine" link="/sports/goals">
            <div class="goals">
              @for (progress of week()!.goals; track progress.goal.id) {
                <div class="goal"><span class="goal-name">{{ progress.goal.label }}</span>
                  <span class="bar" aria-hidden="true"><span [style.width.%]="percent(progress)"></span></span>
                  <span class="amount" [class.is-reached]="progress.reached">{{ amount(progress) }}</span></div>
              }
            </div>
          </app-day-card>
        }
      </ng-template>

      <ng-template #done>
        @if (store.done().length) {
          <section class="done" aria-label="Fait aujourd’hui">
            <button type="button" class="toggle" [attr.aria-expanded]="doneOpen()" (click)="doneOpen.set(!doneOpen())">
              <mat-icon svgIcon="check_circle" class="check" />Fait aujourd’hui ({{ store.done().length }})<mat-icon svgIcon="keyboard_arrow_down" [class.open]="doneOpen()" /></button>
            @if (doneOpen()) {
              <div class="pills">
                @for (item of store.done(); track item.key) {
                  @if (store.undoable(item)) {
                    <button type="button" class="pill" [disabled]="store.pending().has(item.key)" (click)="store.uncheck(item)"
                      [attr.aria-label]="store.uncheckLabel(item)" [title]="store.uncheckLabel(item)">{{ item.doneTitle ?? item.title }}<mat-icon svgIcon="undo" /></button>
                  } @else { <a class="pill" [routerLink]="item.link">{{ item.doneTitle ?? item.title }}</a> }
                }
              </div>
            }
          </section>
        }
      </ng-template>
    </div>
  `,
  styles: [`
    .day { gap: 22px; }
    header { display: flex; flex-wrap: wrap; align-items: center; gap: 12px 28px; }
    h1 { font-weight: 700; letter-spacing: -.02em; }
    .summary { display: flex; min-width: 0; min-height: 44px; flex: 1 1 300px; align-items: center; gap: 12px; }
    .day-ring { width: 44px; height: 44px; }
    .left { min-width: 0; flex: 1 1 auto; font: var(--mat-sys-title-medium); font-size: 17px; font-weight: 600; }
    .night {
      display: inline-flex; min-height: 44px; align-items: center; gap: 6px; padding: 0 14px 0 10px; border-radius: 22px;
      background: var(--mat-sys-surface-container); color: var(--mat-sys-on-surface); white-space: nowrap;
    }
    .night mat-icon { width: 20px; height: 20px; color: var(--mat-sys-on-surface-variant); }
    @media (max-width: 760px) { header { padding-top: 6px; } .left { font-size: 16px; } }
    @media (min-width: 761px) { .summary { flex: 0 1 auto; } .night { margin-left: 8px; } }
    .lo-notice.warn { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 12px; }
    .lo-notice.warn span { flex: 1 1 200px; }
    .columns { display: flex; flex-wrap: wrap; align-items: flex-start; gap: 24px 28px; }
    .column { display: flex; min-width: 0; flex: 1 1 340px; flex-direction: column; gap: 24px; }
    .goals { display: flex; flex-direction: column; gap: 14px; padding: 16px; }
    .goal { display: grid; grid-template-columns: minmax(68px, max-content) 1fr minmax(92px, max-content); align-items: center; gap: 12px; }
    .goal-name { max-width: 120px; overflow-wrap: anywhere; }
    .bar { height: 8px; overflow: hidden; border-radius: 4px; background: var(--mat-sys-surface-container-highest); }
    .bar span { display: block; height: 100%; border-radius: 4px; background: var(--mat-sys-primary); }
    .amount { color: var(--mat-sys-on-surface-variant); text-align: right; }
    .amount.is-reached { color: var(--mat-sys-primary); font-weight: 600; }
    .done { display: flex; flex-direction: column; gap: 4px; }
    .toggle {
      display: flex; min-height: 44px; align-self: flex-start; align-items: center; gap: 6px; padding: 0 4px; border: 0; background: transparent;
      color: var(--mat-sys-on-surface-variant); font-weight: 600;
    }
    .toggle mat-icon { width: 20px; height: 20px; transition: transform .15s; } .toggle mat-icon.open { transform: rotate(180deg); }
    .toggle .check { color: var(--mat-sys-primary); }
    .pills { display: flex; flex-wrap: wrap; gap: 8px; }
    .pill {
      display: inline-flex; min-height: 44px; align-items: center; gap: 6px; padding: 4px 14px; border: 0; border-radius: 22px;
      background: var(--mat-sys-surface-container); color: var(--mat-sys-on-surface-variant); text-align: left;
    }
    .pill:hover { background: var(--mat-sys-surface-container-high); }
    .pill mat-icon { width: 18px; height: 18px; flex: 0 0 auto; }
  `],
})
export class TodayPageComponent implements OnInit {
  readonly store = inject(TodayStore)
  private readonly api = inject(LifeosApiService)
  private readonly day = inject(DayService)
  private readonly usages = inject(UsagesService)
  readonly handset = toSignal(inject(BreakpointObserver).observe(HANDSET_QUERY).pipe(map(state => state.matches)), { initialValue: isHandset() })
  private readonly wellness = signal<TodayWellness[]>([])
  readonly week = signal<TodayWeek | null>(null)
  readonly garmin = signal<TodayGarmin | null>(null)
  readonly error = signal('')
  readonly doneOpen = signal(false)
  readonly date = computed(() => dayTitle(this.day.today()))
  readonly cards = this.store.cards
  /** Kept once everything is ticked, to say so; absent when the day had nothing. */
  readonly hasTodo = computed(() => this.store.items().some(item => (item.kind === 'todo' || item.kind === 'task-routine') && item.section !== 'late'))
  readonly night = computed(() => nightText(this.wellness().find(night => night.date === this.day.today()) ?? null))
  readonly garminWarning = computed(() => {
    const g = this.garmin()
    if (!g || g.state === 'ok' || g.state === 'never') return ''
    return g.waitsForCode ? 'Garmin attend un code pour reprendre la synchro.' : `Garmin : ${g.stateLabel.toLowerCase()}.`
  })
  readonly amount = goalAmount

  constructor() { this.day.onReload(() => this.load()) }

  async ngOnInit(): Promise<void> { await this.load() }

  percent(progress: TodayGoal): number { return Math.min(100, Math.round(progress.achieved * 100 / Math.max(progress.target, 1))) }

  private async load(): Promise<void> {
    const today = this.day.today(), off = this.usages.off()
    this.error.set('')
    const load = async <T>(path: string, query: Record<string, string | number>, set: (value: T) => void) => {
      try { set(await firstValueFrom(this.api.get<T>(path, query))) } catch (error) { this.error.set(apiErrorMessage(error)) }
    }
    await Promise.all([
      off.has('health') ? null : load<TodayWellness[]>('/health/wellness', { from: today, to: today }, value => this.wellness.set(value)),
      off.has('sport') ? null : load<TodayWeek[]>('/sport/weeks', { count: 1 }, value => this.week.set(value.at(-1) ?? null)),
      off.has('sport') && off.has('health') ? null : load<TodayGarmin>('/account/garmin', {}, value => this.garmin.set(value)),
    ])
  }
}
