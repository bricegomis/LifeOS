import { NgTemplateOutlet } from '@angular/common'
import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatSelectModule } from '@angular/material/select'
import { MatSlideToggleModule } from '@angular/material/slide-toggle'
import { MatSnackBar } from '@angular/material/snack-bar'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { ListPageComponent } from '@/app/shared/ui/list-page.component'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { CatalogPhotoComponent } from './catalog-photo.component'
import { ExerciseDialogComponent, type ExerciseDialogResult } from './exercise-dialog.component'
import { ExerciseImageComponent } from './exercise-image.component'
import { ExerciseLogDialogComponent } from './exercise-log-dialog.component'
import { ExerciseProposalsComponent } from './exercise-proposals.component'
import {
  byMuscles, CONTRACTIONS, emptyFilters, EQUIPMENT, idleZones, isZoneSelected, KINDS, LEVELS, matchesFilters, MUSCLES, selectionChips,
  toggleMuscle, toggleZone, weekHeat, ZONES, type ExerciseFilters, type Zone,
} from './exercise-muscles'
import { MuscleMapComponent } from './muscle-map.component'
import { SportsApiService } from './sports-api.service'
import type { CatalogExerciseSummaryDto, ExerciseProposalDto, ExerciseCompletionDto, ExerciseContraction, ExerciseDto, ExerciseKind, ExerciseLevel, ExerciseWeekSetsDto } from './sports.models'

const PAGE = 60

/**
 * The household's exercise library by muscle (ADR 0028): front and back silhouettes coloured by this week's sets,
 * a muscle or a whole zone picked to list the exercises where it is primary, then secondary; filters by place, type,
 * contraction, equipment and level. A row opens the exercise's page; « Faire » notes it done alone. The « Catalogue » tab
 * searches the shared catalogue of 876 exercises the same way; a catalogue exercise opens read-only and can be copied.
 * « Propositions » lists Claude's proposals, to accept or refuse.
 */
@Component({
  selector: 'app-exercises-page',
  standalone: true,
  imports: [
    CatalogPhotoComponent, ExerciseImageComponent, ExerciseProposalsComponent, ListPageComponent, MatButtonModule, MatFormFieldModule, MatIconModule, MatSelectModule, MatSlideToggleModule,
    MuscleMapComponent, NgTemplateOutlet, RouterLink, SkeletonComponent,
  ],
  template: `
    <app-list-page heading="Exercices" intro="La bibliothèque du foyer, par muscle." addLabel="Ajouter un exercice"
      archivedLabel="Afficher les archivés" [(query)]="query" [(showArchived)]="showArchived" (add)="open()">
      <div class="tabs" role="group" aria-label="Source">
        <button type="button" class="tab" [class.is-on]="tab() === 'library'" [attr.aria-pressed]="tab() === 'library'" (click)="setTab('library')">
          Bibliothèque <span class="count">{{ exercises().length }}</span></button>
        <button type="button" class="tab" [class.is-on]="tab() === 'catalog'" [attr.aria-pressed]="tab() === 'catalog'" (click)="setTab('catalog')">
          Catalogue <span class="count">{{ catalog()?.length ?? 876 }}</span></button>
        <button type="button" class="tab" [class.is-on]="tab() === 'proposals'" [attr.aria-pressed]="tab() === 'proposals'" (click)="setTab('proposals')">
          Propositions @if (proposals().length) { <span class="badge-count">{{ proposals().length }}</span> }</button>
      </div>
      @if (tab() === 'proposals') {
        <app-exercise-proposals [proposals]="proposals()" (answered)="dropProposal($event)" />
      } @else {
      <div class="layout">
        <section class="lo-panel map" aria-labelledby="muscles-title">
          <div class="map-head">
            <h2 id="muscles-title">Muscles</h2>
            <mat-slide-toggle [checked]="showHeat()" (change)="showHeat.set($event.checked)">Ma semaine</mat-slide-toggle>
          </div>
          <div class="zones" role="group" aria-label="Zones">
            @for (zone of zones; track zone.code) {
              <button type="button" class="lo-filter-chip" [class.is-on]="zoneOn(zone)" [attr.aria-pressed]="zoneOn(zone)" (click)="pickZone(zone)">
                @if (zoneOn(zone)) { <mat-icon svgIcon="check" /> }{{ zone.name }}
              </button>
            }
          </div>
          <app-muscle-map [selected]="selectedList()" [heat]="showHeat() ? heat() : null" (muscle)="pickMuscle($event)" />
          @if (showHeat()) {
            <div class="legend" aria-hidden="true">
              <span>Séries sur 7 jours</span>
              @for (level of legend; track level.label) { <i [class]="'swatch heat-' + level.value"></i>{{ level.label }} }
            </div>
            @if (idle().length) { <p class="lo-help">Rien cette semaine : <strong>{{ idle().join(', ') }}</strong>.</p> }
          }
          <div class="picked">
            @for (chip of chips(); track chip.label) {
              <button type="button" class="lo-chip removable" (click)="unpick(chip.muscles)" [attr.aria-label]="'Retirer ' + chip.label">
                {{ chip.label }}<mat-icon svgIcon="close" />
              </button>
            } @empty {
              <span class="lo-help">Touche un muscle, ou une zone ci-dessus.</span>
            }
            @if (chips().length) { <button mat-button type="button" (click)="selected.set(empty)">Effacer</button> }
          </div>
        </section>

        <section class="results" aria-label="Exercices">
          <div class="filters">
            <div class="lo-chips" role="group" aria-label="Où">
              @for (place of places; track place.value) {
                <button type="button" class="lo-filter-chip" [class.is-on]="filters().where === place.value" [attr.aria-pressed]="filters().where === place.value"
                  (click)="setFilter({ where: filters().where === place.value ? '' : place.value })">
                  <mat-icon [svgIcon]="place.icon" />{{ place.label }}
                </button>
              }
              @for (kind of kinds; track kind.value) {
                <button type="button" class="lo-filter-chip" [class.is-on]="filters().kinds.has(kind.value)" [attr.aria-pressed]="filters().kinds.has(kind.value)"
                  (click)="toggleKind(kind.value)">
                  @if (filters().kinds.has(kind.value)) { <mat-icon svgIcon="check" /> }{{ kind.label }}
                </button>
              }
            </div>
            <div class="selects">
              <mat-form-field appearance="outline" subscriptSizing="dynamic">
                <mat-label>Contraction</mat-label>
                <mat-select [value]="filters().contraction" (valueChange)="setFilter({ contraction: $event })">
                  <mat-option value="">Toutes</mat-option>
                  @for (c of contractions; track c.value) { <mat-option [value]="c.value">{{ c.label }}</mat-option> }
                </mat-select>
              </mat-form-field>
              <mat-form-field appearance="outline" subscriptSizing="dynamic">
                <mat-label>Matériel</mat-label>
                <mat-select [value]="filters().equipment" (valueChange)="setFilter({ equipment: $event })">
                  <mat-option value="">Tout</mat-option>
                  @for (e of equipment; track e.value) { <mat-option [value]="e.value">{{ e.label }}</mat-option> }
                </mat-select>
              </mat-form-field>
              <mat-form-field appearance="outline" subscriptSizing="dynamic">
                <mat-label>Niveau</mat-label>
                <mat-select [value]="filters().level" (valueChange)="setFilter({ level: $event })">
                  <mat-option value="">Tous</mat-option>
                  @for (l of levels; track l.value) { <mat-option [value]="l.value">{{ l.label }}</mat-option> }
                </mat-select>
              </mat-form-field>
            </div>
          </div>

          @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
          @if (tab() === 'catalog') {
            @if (!catalog()) {
              <app-skeleton [rows]="5" />
            } @else if (selected().size) {
              <h2 class="group-title">Travaillent surtout ces muscles · {{ catalogGroups().primary.length }}</h2>
              <ng-container *ngTemplateOutlet="catalogList; context: { $implicit: catalogGroups().primary }" />
              @if (catalogGroups().secondary.length) {
                <h2 class="group-title">Travaillent aussi · {{ catalogGroups().secondary.length }}</h2>
                <ng-container *ngTemplateOutlet="catalogList; context: { $implicit: catalogGroups().secondary }" />
              }
            } @else {
              <h2 class="group-title">Catalogue · {{ catalogShown().length }}</h2>
              <ng-container *ngTemplateOutlet="catalogList; context: { $implicit: catalogShown() }" />
            }
            <p class="lo-help">Catalogue libre (free-exercise-db) traduit en français. Pour l’isométrie et la rééducation, demande à Claude : il crée l’exercice dans ta bibliothèque.</p>
          } @else if (!loaded()) {
            <app-skeleton [rows]="5" />
          } @else if (selected().size) {
            <h2 class="group-title">Travaillent surtout ces muscles · {{ groups().primary.length }}</h2>
            @if (groups().primary.length) {
              <ng-container *ngTemplateOutlet="list; context: { $implicit: groups().primary }" />
            } @else {
              <p class="lo-empty">Aucun exercice de la bibliothèque ne travaille surtout ces muscles. Regarde le catalogue, ou demande à Claude d’en proposer.</p>
            }
            @if (groups().secondary.length) {
              <h2 class="group-title">Travaillent aussi · {{ groups().secondary.length }}</h2>
              <ng-container *ngTemplateOutlet="list; context: { $implicit: groups().secondary }" />
            }
          } @else {
            <h2 class="group-title">Tous les exercices · {{ shown().length }}</h2>
            @if (shown().length) {
              <ng-container *ngTemplateOutlet="list; context: { $implicit: shown() }" />
            } @else {
              <p class="lo-empty">{{ exercises().length ? 'Aucun résultat.' : 'Aucun exercice. Ajoute par exemple « Chaise contre le mur », ou pioche dans le catalogue.' }}</p>
            }
          }
        </section>
      </div>
      }

      <ng-template #catalogList let-items>
        @if (items.length) {
          <div class="lo-list">
            @for (item of items.slice(0, limit()); track item.id) {
              <div class="lo-row">
                <a class="lo-row-main" [routerLink]="['/sports/catalog', item.id]">
                  <app-catalog-photo [catalogId]="item.id" [count]="item.photos" [alt]="'Photo : ' + item.name" />
                  <span class="lo-row-text">
                    <span class="lo-row-title">{{ item.name }}
                      @if (item.atGym && !item.atHome) { <span class="lo-tag">Salle</span> }
                      @if (item.libraryExerciseId) { <span class="lo-tag is-ok">Dans ta bibliothèque</span> }
                    </span>
                    <span class="lo-row-sub">{{ summary(item) }}</span>
                    <span class="muscles">
                      @for (m of item.primaryMuscles; track m) { <strong [class.hit]="selected().has(m)">{{ muscleName(m) }}</strong> }
                      @for (m of item.secondaryMuscles; track m) { <span [class.hit]="selected().has(m)">{{ muscleName(m) }}</span> }
                    </span>
                  </span>
                </a>
              </div>
            }
          </div>
          @if (items.length > limit()) {
            <button mat-stroked-button type="button" class="more" (click)="limit.set(limit() + page)">Afficher plus ({{ items.length - limit() }} restants)</button>
          }
        } @else {
          <p class="lo-empty">Aucun exercice du catalogue pour ces filtres.</p>
        }
      </ng-template>

      <ng-template #list let-items>
        <div class="lo-list">
          @for (exercise of items; track exercise.id) {
            <div class="lo-row">
              <a class="lo-row-main" [routerLink]="['/sports/exercise', exercise.id]">
                <app-exercise-image [exerciseId]="exercise.id" [hasImage]="exercise.hasImage" [version]="exercise.photos[0]?.id ?? ''" [alt]="'Photo : ' + exercise.name" />
                <span class="lo-row-text">
                  <span class="lo-row-title">{{ exercise.name }}
                    @if (exercise.atGym && !exercise.atHome) { <span class="lo-tag">Salle</span> }
                    @if (exercise.isArchived) { <span class="lo-tag is-off">Archivé</span> }
                  </span>
                  <span class="lo-row-sub">{{ summary(exercise) }}</span>
                  @if (exercise.primaryMuscles.length) {
                    <span class="muscles">
                      @for (m of exercise.primaryMuscles; track m) { <strong [class.hit]="selected().has(m)">{{ muscleName(m) }}</strong> }
                      @for (m of exercise.secondaryMuscles; track m) { <span [class.hit]="selected().has(m)">{{ muscleName(m) }}</span> }
                    </span>
                  }
                </span>
              </a>
              @if (!exercise.isArchived) {
                <span class="lo-row-action">
                  <button mat-stroked-button type="button" (click)="log(exercise)" [attr.aria-label]="'Faire l’exercice ' + exercise.name + ' hors routine'">
                    <mat-icon svgIcon="fitness_center" />Faire</button>
                </span>
              }
            </div>
          }
        </div>
      </ng-template>
    </app-list-page>
  `,
  styles: [`
    .tabs { display: flex; gap: 4px; border-bottom: 1px solid var(--mat-sys-outline-variant); margin-bottom: 12px; }
    .tab { border: 0; background: none; padding: 10px 14px 9px; border-bottom: 3px solid transparent; color: var(--mat-sys-on-surface-variant);
      font: var(--mat-sys-title-small); cursor: pointer; }
    .tab.is-on { color: var(--mat-sys-primary); border-bottom-color: var(--mat-sys-primary); }
    .tab .count { font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
    .more { margin-top: 8px; }
    .badge-count { display: inline-block; min-width: 18px; padding: 0 6px; border-radius: 9px; background: var(--mat-sys-error); color: var(--mat-sys-on-error);
      font: var(--mat-sys-label-small); line-height: 18px; text-align: center; }
    .layout { display: grid; grid-template-columns: minmax(260px, 320px) minmax(0, 1fr); gap: 16px; align-items: start; }
    .map { position: sticky; top: 8px; display: flex; flex-direction: column; gap: 8px; }
    .map-head { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
    .map-head h2, .group-title { margin: 0; font: var(--mat-sys-title-small); }
    .group-title { margin: 12px 2px 8px; color: var(--mat-sys-on-surface-variant); }
    .zones, .lo-chips { display: flex; gap: 6px; overflow-x: auto; scrollbar-width: none; padding-bottom: 2px; }
    .zones .lo-filter-chip, .lo-chips .lo-filter-chip { flex: none; white-space: nowrap; cursor: pointer; }
    .legend { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
    .swatch { display: inline-block; width: 14px; height: 14px; border-radius: 4px; background: var(--mat-sys-surface-container-highest); }
    .swatch.heat-1 { background: var(--mat-sys-tertiary-container); }
    .swatch.heat-2 { background: color-mix(in srgb, var(--mat-sys-tertiary) 35%, var(--mat-sys-tertiary-container)); }
    .swatch.heat-3 { background: color-mix(in srgb, var(--mat-sys-tertiary) 70%, var(--mat-sys-tertiary-container)); }
    .swatch.heat-4 { background: var(--mat-sys-tertiary); }
    .picked { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; min-height: 36px; }
    .removable { display: inline-flex; align-items: center; gap: 4px; border: 0; cursor: pointer; }
    .removable mat-icon { width: 16px; height: 16px; }
    .filters { display: flex; flex-direction: column; gap: 8px; }
    .selects { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
    .muscles { display: flex; flex-wrap: wrap; gap: 0 8px; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
    .muscles strong { color: var(--mat-sys-on-surface); font-weight: 500; }
    .muscles .hit { border-radius: 4px; padding: 0 4px; background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); }
    .lo-row-title .lo-tag { margin-left: 6px; }
    @media (max-width: 900px) {
      .layout { grid-template-columns: minmax(0, 1fr); }
      .map { position: static; }
      app-muscle-map { --muscle-map-height: 300px; }
    }
    @media (max-width: 600px) { .selects { grid-template-columns: minmax(0, 1fr); } }
  `],
})
export class ExercisesPageComponent implements OnInit {
  private readonly api = inject(SportsApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  private readonly route = inject(ActivatedRoute)
  readonly empty: ReadonlySet<string> = new Set()
  readonly zones = ZONES
  readonly places = [{ value: 'home' as const, label: 'Maison', icon: 'home' }, { value: 'gym' as const, label: 'Salle', icon: 'exercise' }]
  readonly kinds = labels(KINDS) as { value: ExerciseKind, label: string }[]
  readonly contractions = labels(CONTRACTIONS) as { value: ExerciseContraction, label: string }[]
  readonly levels = labels(LEVELS) as { value: ExerciseLevel, label: string }[]
  readonly equipment = labels(EQUIPMENT)
  readonly legend = [{ value: 0, label: '0' }, { value: 1, label: '1-2' }, { value: 2, label: '3-5' }, { value: 3, label: '6-9' }, { value: 4, label: '10+' }]
  readonly page = PAGE
  readonly tab = signal<'library' | 'catalog' | 'proposals'>('library')
  readonly catalog = signal<CatalogExerciseSummaryDto[] | null>(null)
  readonly limit = signal(PAGE)
  readonly proposals = signal<ExerciseProposalDto[]>([])
  readonly query = signal('')
  readonly showArchived = signal(false)
  readonly showHeat = signal(true)
  readonly loaded = signal(false)
  readonly error = signal('')
  readonly exercises = signal<ExerciseDto[]>([])
  readonly week = signal<ExerciseWeekSetsDto[]>([])
  readonly selected = signal<ReadonlySet<string>>(new Set())
  readonly filters = signal<ExerciseFilters>(emptyFilters())
  readonly selectedList = computed(() => [...this.selected()])
  readonly chips = computed(() => selectionChips(this.selected()))
  readonly heat = computed(() => weekHeat(this.exercises(), this.week()))
  readonly idle = computed(() => idleZones(this.heat()))
  readonly shown = computed(() => {
    const filters = { ...this.filters(), query: this.query() }
    return this.exercises().filter(e => (this.showArchived() || !e.isArchived) && matchesFilters(e, filters))
      .sort((a, b) => a.name.localeCompare(b.name, 'fr'))
  })
  readonly groups = computed(() => byMuscles(this.shown(), this.selected()))
  readonly catalogShown = computed(() => {
    const filters = { ...this.filters(), query: this.query() }
    return (this.catalog() ?? []).filter(e => matchesFilters(e, filters))
  })
  readonly catalogGroups = computed(() => byMuscles(this.catalogShown(), this.selected()))

  async ngOnInit(): Promise<void> {
    const muscles = (this.route.snapshot.queryParamMap.get('muscles') ?? '').split(',').filter(m => m in MUSCLES)
    if (muscles.length) this.selected.set(new Set(muscles))
    const tab = this.route.snapshot.queryParamMap.get('tab')
    if (tab === 'catalog' || tab === 'proposals') void this.setTab(tab)
    await this.load()
  }

  dropProposal(id: string): void { this.proposals.set(this.proposals().filter(p => p.id !== id)) }

  async setTab(tab: 'library' | 'catalog' | 'proposals'): Promise<void> {
    this.tab.set(tab)
    this.limit.set(PAGE)
    if (tab !== 'catalog' || this.catalog()) return
    try { this.catalog.set(await firstValueFrom(this.api.exerciseCatalog())) }
    catch (error) { this.error.set(apiErrorMessage(error)); this.catalog.set([]) }
  }

  zoneOn(zone: Zone): boolean { return isZoneSelected(this.selected(), zone) }
  pickZone(zone: Zone): void { this.selected.set(toggleZone(this.selected(), zone)) }
  pickMuscle(muscle: string): void { this.selected.set(toggleMuscle(this.selected(), muscle)) }
  unpick(muscles: readonly string[]): void { this.selected.set(new Set([...this.selected()].filter(m => !muscles.includes(m)))) }
  setFilter(change: Partial<ExerciseFilters>): void { this.filters.set({ ...this.filters(), ...change }) }
  toggleKind(kind: ExerciseKind): void {
    const kinds = new Set(this.filters().kinds)
    if (!kinds.delete(kind)) kinds.add(kind)
    this.setFilter({ kinds })
  }
  muscleName(muscle: string): string { return MUSCLES[muscle] ?? muscle }
  summary(exercise: Pick<ExerciseDto, 'kind' | 'contraction' | 'equipment'>): string {
    return [exercise.kind ? KINDS[exercise.kind] : null, exercise.contraction ? CONTRACTIONS[exercise.contraction] : null,
      exercise.equipment.map(code => EQUIPMENT[code] ?? code).join(', ') || null].filter(Boolean).join(' · ') || 'Fiche à compléter'
  }

  async open(): Promise<void> {
    const result = await firstValueFrom(openEditor<ExerciseDialogComponent, ExerciseDto | null, ExerciseDialogResult>(
      this.dialog, ExerciseDialogComponent, null).afterClosed())
    if (!result) return
    this.snack.open(result.message, undefined, { duration: 4000 })
    await this.router.navigate(['/sports/exercise', result.exercise.id])
  }

  async log(exercise: ExerciseDto): Promise<void> {
    const done = await firstValueFrom(openEditor<ExerciseLogDialogComponent, ExerciseDto, ExerciseCompletionDto>(
      this.dialog, ExerciseLogDialogComponent, exercise).afterClosed())
    if (!done) return
    this.snack.open(`« ${exercise.name} » noté`, undefined, { duration: 4000 })
    this.week.set(await firstValueFrom(this.api.exerciseWeek()))
  }

  private async load(): Promise<void> {
    try {
      const [exercises, week, proposals] = await Promise.all([firstValueFrom(this.api.exercises(true)), firstValueFrom(this.api.exerciseWeek()),
        firstValueFrom(this.api.exerciseProposals())])
      this.exercises.set(exercises)
      this.proposals.set(proposals)
      this.week.set(week)
      this.error.set('')
    } catch (error) {
      this.error.set(apiErrorMessage(error))
    } finally {
      this.loaded.set(true)
    }
  }
}

function labels<T extends string>(record: Readonly<Record<T, string>>): { value: T, label: string }[] {
  return (Object.entries(record) as [T, string][]).map(([value, label]) => ({ value, label }))
}
