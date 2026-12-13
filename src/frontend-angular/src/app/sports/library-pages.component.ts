import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatSnackBar } from '@angular/material/snack-bar'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { ListPageComponent, matchesQuery } from '@/app/shared/ui/list-page.component'
import {
  ChallengeDialogComponent, GoalDialogComponent, type GoalDialogData, type LibraryDialogResult, TemplateDialogComponent, type TemplateDialogData,
} from './library-dialogs.component'
import { upcomingTargets } from './session-follow-up'
import { challengeUnitLabel, dayMonth, decimal, duration, integer } from './sport-format'
import { SportsApiService } from './sports-api.service'
import type { ChallengeReportDto, SportGuidelinesDto, SportOption, SportTemplateDto, WeeklyGoalDto } from './sports.models'

/** Daily challenges (ADR 0013): one page, each challenge opens its window. */
@Component({
  selector: 'app-challenges-page',
  standalone: true,
  imports: [ListPageComponent, MatIconModule],
  template: `
    <app-list-page heading="Défis" intro="Un volume à atteindre chaque jour, par séries cumulées." addLabel="Ajouter un défi"
      archivedLabel="Afficher les arrêtés" [(query)]="query" [(showArchived)]="showStopped" (add)="open(null)">
      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (loaded()) {
        @if (shown().length) {
          <div class="lo-list">
            @for (report of shown(); track report.challenge.id) {
              <div class="lo-row">
                <button type="button" class="lo-row-main" (click)="open(report)">
                  <span class="lo-lead-icon" aria-hidden="true"><mat-icon svgIcon="local_fire_department" /></span>
                  <span class="lo-row-text"><span class="lo-row-title">{{ report.challenge.name }}</span>
                    <span class="lo-row-sub">{{ summary(report) }}</span></span>
                  @if (!report.challenge.isActive) { <span class="lo-tag">Arrêté</span> }
                </button>
              </div>
            }
          </div>
        } @else { <p class="lo-empty">{{ challenges().length ? 'Aucun résultat.' : 'Aucun défi. Ajoute par exemple « 100 pompes par jour ».' }}</p> }
      }
    </app-list-page>
  `,
})
export class ChallengesPageComponent implements OnInit {
  private readonly api = inject(SportsApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  readonly query = signal('')
  readonly showStopped = signal(false)
  readonly loaded = signal(false)
  readonly error = signal('')
  readonly challenges = signal<ChallengeReportDto[]>([])
  readonly shown = computed(() => this.challenges()
    .filter(report => (this.showStopped() || report.challenge.isActive) && matchesQuery(report.challenge.name, this.query())))

  async ngOnInit(): Promise<void> { await this.load() }

  summary(report: ChallengeReportDto): string {
    const jokers = report.challenge.jokersPerWeek
    return `${integer(report.challenge.dailyTarget)} ${challengeUnitLabel(report.challenge.unit)} par jour · ${jokers} joker${jokers > 1 ? 's' : ''} par semaine`
  }

  async open(report: ChallengeReportDto | null): Promise<void> {
    const result = await firstValueFrom(openEditor<ChallengeDialogComponent, unknown, LibraryDialogResult>(
      this.dialog, ChallengeDialogComponent, report?.challenge ?? null).afterClosed())
    if (!result) return
    this.snack.open(result.message, undefined, { duration: 4000 })
    await this.load()
  }

  private async load(): Promise<void> {
    try { this.challenges.set(await firstValueFrom(this.api.challenges(0, true))); this.error.set('') }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loaded.set(true) }
  }
}

/**
 * « Objectifs et consignes » (ADR 0013, ADR 0015, ADR 0036): the weekly goals — what is counted, a target changed from the current
 * week, a volume goal growing each week with its next targets — and the guidelines for Claude, free text that is not counted.
 */
@Component({
  selector: 'app-goals-page',
  standalone: true,
  imports: [FormsModule, ListPageComponent, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <app-list-page heading="Objectifs et consignes"
      intro="Ce que tu vises chaque semaine ; seules les séances faites comptent. Claude les lit avec tes consignes, tes séances faites et ta récupération avant de proposer des séances."
      addLabel="Ajouter un objectif" [(query)]="query" (add)="open(null)">
      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (loaded()) {
        @if (shown().length) {
          <div class="lo-list">
            @for (goal of shown(); track goal.id) {
              <div class="lo-row">
                <button type="button" class="lo-row-main" (click)="open(goal)">
                  <span class="lo-lead-icon" aria-hidden="true"><mat-icon [svgIcon]="goal.kind === 'volume' ? 'route' : 'flag'" /></span>
                  <span class="lo-row-text">
                    <span class="lo-row-title">{{ goal.label }}</span>
                    <span class="lo-row-sub">{{ goal.growthFrom ? 'Depuis la semaine du ' + dayMonth(goal.growthFrom) : goal.kindLabel }}</span>
                    @if (goal.growthPercent) {
                      <span class="weeks">
                        @for (week of upcoming(goal); track week.monday) { <span class="lo-tag" [class.is-ok]="week.current">{{ week.label }}</span> }
                      </span>
                    }
                  </span>
                </button>
              </div>
            }
          </div>
        } @else { <p class="lo-empty">{{ goals().length ? 'Aucun résultat.' : 'Aucun objectif. Ajoute par exemple « 3 séances par semaine » ou « Course 30 km, +5 % par semaine ».' }}</p> }

        <section class="lo-panel guidelines" aria-labelledby="guidelines-title">
          <h2 id="guidelines-title">Consignes pour Claude</h2>
          <p class="lo-help">Ce qui ne se compte pas : repos, séances et routines qui ne vont pas ensemble, habitudes. Les chiffres vont dans les objectifs.
            Claude lit ces consignes, tes objectifs, tes séances faites et ta récupération Garmin avant chaque proposition, et dit quand il s’en écarte ; l’appli ne les vérifie pas.</p>
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Consignes</mat-label>
            <textarea matInput name="guidelines" rows="8" maxlength="4000" [ngModel]="text()" (ngModelChange)="text.set($event)"
              placeholder="Pas de routine des jambes la veille, le jour ou le lendemain d’un footing. Un jour de repos par semaine."></textarea>
          </mat-form-field>
          <div class="lo-actions">
            <span class="lo-muted grow">{{ updatedLine() }}</span>
            <button mat-flat-button type="button" [disabled]="saving() || text().trim() === (guidelines()?.text ?? '')" (click)="saveGuidelines()">Enregistrer</button>
          </div>
        </section>
      }
    </app-list-page>
  `,
  styles: [`
    .weeks { display: flex; flex-wrap: wrap; gap: 4px; margin-top: 4px; }
    .guidelines { margin-top: 24px; }
    .grow { flex: 1 1 auto; }
  `],
})
export class GoalsPageComponent implements OnInit {
  private readonly api = inject(SportsApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  readonly query = signal('')
  readonly loaded = signal(false)
  readonly error = signal('')
  readonly saving = signal(false)
  readonly goals = signal<WeeklyGoalDto[]>([])
  readonly guidelines = signal<SportGuidelinesDto | null>(null)
  readonly text = signal('')
  readonly today = signal('')
  readonly shown = computed(() => this.goals().filter(goal => matchesQuery(goal.label, this.query())))
  readonly dayMonth = dayMonth

  async ngOnInit(): Promise<void> { await this.load() }

  upcoming(goal: WeeklyGoalDto): { monday: string, label: string, current: boolean }[] { return upcomingTargets(goal, this.today()) }

  updatedLine(): string {
    const g = this.guidelines()
    if (!g?.updatedAt) return 'Jamais écrites.'
    return `Modifiées ${g.updatedBy === 'assistant' ? 'par Claude' : 'par toi'} le ${dayMonth(g.updatedAt.slice(0, 10))}`
  }

  async open(goal: WeeklyGoalDto | null): Promise<void> {
    let data: GoalDialogData
    try {
      const [catalog, templates] = await Promise.all([firstValueFrom(this.api.catalog()), firstValueFrom(this.api.templates())])
      data = { goal, sports: catalog.sports, templates, today: catalog.today }
    } catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }); return }
    const result = await firstValueFrom(openEditor<GoalDialogComponent, GoalDialogData, LibraryDialogResult>(this.dialog, GoalDialogComponent, data).afterClosed())
    if (!result) return
    this.snack.open(result.message, undefined, { duration: 4000 })
    await this.load()
  }

  async saveGuidelines(): Promise<void> {
    if (this.saving()) return
    this.saving.set(true)
    try {
      const saved = await firstValueFrom(this.api.saveGuidelines(this.text().trim()))
      this.guidelines.set(saved); this.text.set(saved.text)
      this.snack.open('Consignes enregistrées ; Claude les lira à la prochaine proposition', undefined, { duration: 4000 })
    } catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 6000 }) }
    finally { this.saving.set(false) }
  }

  private async load(): Promise<void> {
    try {
      const [goals, guidelines, catalog] = await Promise.all([firstValueFrom(this.api.goals()), firstValueFrom(this.api.guidelines()), firstValueFrom(this.api.catalog())])
      const untouched = this.text() === (this.guidelines()?.text ?? '')
      this.goals.set(goals); this.today.set(catalog.today); this.guidelines.set(guidelines)
      if (untouched) this.text.set(guidelines.text)
      this.error.set('')
    }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loaded.set(true) }
  }
}

/** Session templates (ADR 0013): created and edited on the phone as on the computer (ADR 0015). */
@Component({
  selector: 'app-templates-page',
  standalone: true,
  imports: [ListPageComponent, MatIconModule],
  template: `
    <app-list-page heading="Séances types" intro="Des séances prêtes à enregistrer en un geste." addLabel="Ajouter une séance type"
      archivedLabel="Afficher les archivées" [(query)]="query" [(showArchived)]="showArchived" (add)="open(null)">
      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (loaded()) {
        @if (shown().length) {
          <div class="lo-list">
            @for (template of shown(); track template.id) {
              <div class="lo-row">
                <button type="button" class="lo-row-main" (click)="open(template)">
                  <span class="lo-lead-icon" aria-hidden="true"><mat-icon svgIcon="directions_run" /></span>
                  <span class="lo-row-text"><span class="lo-row-title">{{ template.name }}</span><span class="lo-row-sub">{{ summary(template) }}</span></span>
                  @if (template.isArchived) { <span class="lo-tag">Archivée</span> }
                </button>
              </div>
            }
          </div>
        } @else { <p class="lo-empty">{{ templates().length ? 'Aucun résultat.' : 'Aucune séance type. Ajoute par exemple « Footing 45 min ».' }}</p> }
      }
    </app-list-page>
  `,
})
export class TemplatesPageComponent implements OnInit {
  private readonly api = inject(SportsApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  readonly query = signal('')
  readonly showArchived = signal(false)
  readonly loaded = signal(false)
  readonly error = signal('')
  readonly templates = signal<SportTemplateDto[]>([])
  private sports: SportOption[] = []
  readonly shown = computed(() => this.templates()
    .filter(template => (this.showArchived() || !template.isArchived) && matchesQuery(template.name, this.query())))

  async ngOnInit(): Promise<void> {
    try { this.sports = (await firstValueFrom(this.api.catalog())).sports } catch { /* shown by load */ }
    await this.load()
  }

  summary(template: SportTemplateDto): string {
    const bits = [template.sportLabel, duration(template.durationMinutes)]
    if (template.distanceKm !== null) bits.push(`${decimal(template.distanceKm)} km`)
    bits.push(`${integer(template.calories)} kcal`)
    return bits.join(' · ')
  }

  async open(template: SportTemplateDto | null): Promise<void> {
    const result = await firstValueFrom(openEditor<TemplateDialogComponent, TemplateDialogData, LibraryDialogResult>(
      this.dialog, TemplateDialogComponent, { template, sports: this.sports }).afterClosed())
    if (!result) return
    this.snack.open(result.message, undefined, { duration: 4000 })
    await this.load()
  }

  private async load(): Promise<void> {
    try { this.templates.set(await firstValueFrom(this.api.templates())); this.error.set('') }
    catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.loaded.set(true) }
  }
}
