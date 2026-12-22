import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { CheckRowComponent } from '@/app/shared/ui/check-row.component'
import {
  nextDayLabel, openPass, routineAction, routinePercent, routineRowLine,
} from './routine-format'
import { SportsApiService } from './sports-api.service'
import type { RoutineReportDto } from './sports.models'
import { DayService } from '@/app/core/navigation/day.service'

/** Today's routines on the sport home (ADR 0014, ADR 0015, ADR 0023): one row per planned routine with its passes of the day. */
@Component({
  selector: 'app-routines-today',
  standalone: true,
  imports: [CheckRowComponent, MatButtonModule, MatIconModule, RouterLink],
  template: `
    @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
    @if (loaded() && (routines().length || !error())) {
      <section class="lo-section" aria-labelledby="sport-routines">
        <div class="lo-section-head"><h2 id="sport-routines">Routines du jour</h2>
          <a mat-button routerLink="/sports/routines"><mat-icon svgIcon="tune" />Gérer</a></div>
        @if (!routines().length) {
          <p class="lo-muted">Aucune routine. Crée tes exercices puis une routine quotidienne, sur les pages Exercices et Routines.</p>
        }
        @if (planned().length) {
          <div class="lo-list">
            @for (report of planned(); track report.routine.id) {
              <app-check-row [title]="report.routine.name" [sub]="subLine(report)" [link]="['/sports/routine', report.routine.id]" tone="sport"
                [checkable]="false" [indent]="false" [done]="report.completedToday && !openPass(report)" [percent]="openPass(report) ? routinePercent(report) : null">
                <button rowAction mat-flat-button type="button" [class.tonal]="report.completedToday && !openPass(report)" [disabled]="pending() === report.routine.id"
                  (click)="go(report)" [attr.aria-label]="routineAction(report) + ' « ' + report.routine.name + ' »'"><mat-icon svgIcon="play_arrow" />{{ routineAction(report) }}</button>
              </app-check-row>
            }
          </div>
        }
        @for (report of off(); track report.routine.id) {
          <div class="routine-off"><strong>{{ report.routine.name }}</strong><span class="lo-muted">{{ nextDayLabel(report.today, report.nextPlannedDay) }}</span></div>
        }
      </section>
    }
  `,
  styles: [`
    .tonal { --mat-button-filled-container-color: var(--mat-sys-secondary-container); --mat-button-filled-label-text-color: var(--mat-sys-on-secondary-container); }
    .routine-off { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 8px; padding: 12px 16px; border: 1px dashed var(--mat-sys-outline-variant); border-radius: 12px; }
  `],
})
export class RoutinesTodayComponent implements OnInit {
  private readonly api = inject(SportsApiService)
  private readonly router = inject(Router)
  private readonly snack = inject(MatSnackBar)
  readonly loaded = signal(false)
  readonly error = signal('')
  readonly pending = signal('')
  readonly routines = signal<RoutineReportDto[]>([])
  readonly planned = computed(() => this.routines().filter(report => report.plannedToday))
  readonly off = computed(() => this.routines().filter(report => !report.plannedToday))

  readonly routinePercent = routinePercent
  readonly routineAction = routineAction
  readonly nextDayLabel = nextDayLabel
  readonly openPass = openPass
  readonly subLine = routineRowLine

  constructor() { inject(DayService).onReload(() => this.load()) }

  async ngOnInit(): Promise<void> { await this.load() }

  private async load(): Promise<void> {
    try { this.routines.set(await firstValueFrom(this.api.routines(1))); this.error.set('') }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loaded.set(true) }
  }

  /** Continues the open pass, or opens a new one, then goes to the routine. */
  async go(report: RoutineReportDto): Promise<void> {
    this.pending.set(report.routine.id)
    try {
      if (!openPass(report)) await firstValueFrom(this.api.startSession(report.routine.id))
      await this.router.navigate(['/sports/routine', report.routine.id])
    } catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }) }
    finally { this.pending.set('') }
  }
}
