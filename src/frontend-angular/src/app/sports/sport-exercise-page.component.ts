import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { DomSanitizer } from '@angular/platform-browser'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { ExerciseDialogComponent, type ExerciseDialogResult } from './exercise-dialog.component'
import { ExerciseImageComponent } from './exercise-image.component'
import { ExerciseLogDialogComponent } from './exercise-log-dialog.component'
import { cardTags, MUSCLES, textLines, whereLabel, youtubeEmbed } from './exercise-muscles'
import { ExercisePhotosDialogComponent } from './exercise-photos-dialog.component'
import { ExerciseRoutineDialogComponent } from './exercise-routine-dialog.component'
import { MuscleMapComponent } from './muscle-map.component'
import { exerciseSummary, targetText } from './routine-format'
import { SportsApiService } from './sports-api.service'
import type { ExerciseCompletionDto, ExerciseDto, RoutineDto } from './sports.models'

/**
 * One exercise (ADR 0028): its photos, type and tags, « Faire », « Au chrono » and « Ajouter à une routine », then
 * what a physiotherapist would note — indications, precautions, the muscles on a small silhouette (a touch lists that
 * muscle's exercises), the steps, the easier and harder variants, the video — and the routines that use it.
 * A shared exercise (common to every household) is read-only: no edit, no photo change.
 */
@Component({
  selector: 'app-sport-exercise-page',
  standalone: true,
  imports: [ExerciseImageComponent, MatButtonModule, MatIconModule, MuscleMapComponent, RouterLink, SkeletonComponent],
  template: `
    <div class="lo-page exercise-page">
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if (!exercise()) {
        @if (!error()) { <app-skeleton variant="page" /> }
      } @else {
        @let e = exercise()!;
        <header class="head">
          <a mat-icon-button class="lo-back-link lo-desktop-only" routerLink="/sports/exercises" aria-label="Retour aux exercices"><mat-icon svgIcon="arrow_back" /></a>
          <div class="lo-page-title">
            <h1>{{ e.name }}</h1>
            <span class="lo-muted">{{ summary() }}</span>
            @if (e.aliases?.length) { <span class="aliases">@for (a of e.aliases; track a) { <span class="lo-tag">{{ a }}</span> }</span> }
          </div>
          <button mat-icon-button type="button" [class.favorite]="e.favorite" [attr.aria-pressed]="!!e.favorite" (click)="toggleFavorite()"
            aria-label="Favori" [title]="e.favorite ? 'Retirer des favoris' : 'Mettre en favori'">
            <mat-icon [svgIcon]="e.favorite ? 'star_fill' : 'star'" /></button>
          @if (!e.isArchived && !e.shared) {
            <button mat-flat-button type="button" class="lo-desktop-only" (click)="edit()"><mat-icon svgIcon="edit" />Modifier</button>
            <button mat-icon-button type="button" class="lo-phone-only" (click)="edit()" aria-label="Modifier l’exercice" title="Modifier l’exercice"><mat-icon svgIcon="edit" /></button>
          }
        </header>

        <div class="columns">
          <div class="main">
            <section class="gallery" aria-label="Photos">
              @if (photo(); as current) {
                <div class="frame">
                  <app-exercise-image [exerciseId]="e.id" [photoId]="current.id" [fill]="true" [size]="0" [alt]="e.name + (current.caption ? ', ' + current.caption : '')" [zoomable]="true" />
                  @if (current.caption || e.photos.length > 1) {
                    <span class="caption">{{ current.caption }}{{ current.caption && e.photos.length > 1 ? ' · ' : '' }}{{ e.photos.length > 1 ? (index() + 1) + '/' + e.photos.length : '' }}</span>
                  }
                  @if (e.photos.length > 1) {
                    <button mat-icon-button type="button" class="nav prev" (click)="step(-1)" aria-label="Photo précédente"><mat-icon svgIcon="chevron_left" /></button>
                    <button mat-icon-button type="button" class="nav next" (click)="step(1)" aria-label="Photo suivante"><mat-icon svgIcon="chevron_right" /></button>
                  }
                </div>
                @if (e.photos.length > 1) {
                  <div class="thumbs">
                    @for (p of e.photos; track p.id; let i = $index) {
                      <button type="button" class="thumb" [class.is-on]="i === index()" (click)="index.set(i)" [attr.aria-label]="'Photo ' + (i + 1) + (p.caption ? ' : ' + p.caption : '')">
                        <app-exercise-image [exerciseId]="e.id" [photoId]="p.id" [size]="52" />
                      </button>
                    }
                  </div>
                }
              } @else {
                <div class="frame empty"><mat-icon svgIcon="image" /><span>Pas encore de photo.</span></div>
              }
              @if (!e.isArchived && !e.shared) {
                <button mat-button type="button" (click)="photos()"><mat-icon svgIcon="add_a_photo" />{{ e.photos.length ? 'Gérer les photos' : 'Ajouter une photo' }}</button>
              }
            </section>

            <div class="tags">
              @for (tag of tags(); track tag) { <span class="lo-tag">{{ tag }}</span> }
              <span class="lo-tag"><mat-icon [svgIcon]="e.atHome ? 'home' : 'exercise'" />{{ where() }}</span>
              @if (e.shared) { <span class="lo-tag" title="Le même pour tous les foyers ; il ne se modifie pas">Commun</span> }
              @if (e.isArchived) { <span class="lo-tag is-off">Archivé</span> }
            </div>

            @if (!e.isArchived) {
              <div class="actions">
                <button mat-flat-button type="button" (click)="log()"><mat-icon svgIcon="fitness_center" />Faire</button>
                @if (e.measure === 'hold') {
                  <a mat-stroked-button [routerLink]="['/sports/exercise', e.id, 'run']"><mat-icon svgIcon="timer" />Au chrono</a>
                }
                <button mat-stroked-button type="button" (click)="addToRoutine()"><mat-icon svgIcon="playlist_add" />Ajouter à une routine</button>
              </div>
            }

            @if (e.atGym && e.homeAlternative) {
              <p class="lo-notice home"><mat-icon svgIcon="home" /><span><strong>À la maison :</strong> {{ e.homeAlternative }}</span></p>
            }

            @if (e.rxStandard || e.scaling) {
              <section class="lo-panel" aria-labelledby="rx">
                <h2 id="rx"><mat-icon svgIcon="fitness_center" />Rx et scaled</h2>
                <dl class="rx">
                  @if (e.rxStandard) { <div><dt>Rx</dt><dd>{{ e.rxStandard }}</dd></div> }
                  @if (e.scaling) { <div><dt>Scaled</dt><dd>{{ e.scaling }}</dd></div> }
                </dl>
              </section>
            }

            @if (indications().length) {
              <section class="lo-panel" aria-labelledby="indications">
                <h2 id="indications"><mat-icon svgIcon="target" />Indications</h2>
                <ul>@for (line of indications(); track $index) { <li>{{ line }}</li> }</ul>
              </section>
            }
            @if (precautions().length) {
              <section class="lo-panel precautions" aria-labelledby="precautions">
                <h2 id="precautions"><mat-icon svgIcon="warning" />Précautions</h2>
                <ul>@for (line of precautions(); track $index) { <li>{{ line }}</li> }</ul>
              </section>
            }
            @if (steps().length) {
              <section class="lo-panel" aria-labelledby="steps">
                <h2 id="steps"><mat-icon svgIcon="format_list_numbered" />Consigne</h2>
                @if (steps().length > 1) {
                  <ol>@for (line of steps(); track $index) { <li>{{ line }}</li> }</ol>
                } @else { <p>{{ steps()[0] }}</p> }
              </section>
            }
            @if (e.videoUrl) {
              <section class="lo-panel" aria-labelledby="video">
                <h2 id="video"><mat-icon svgIcon="smart_display" />Vidéo</h2>
                @if (embed(); as src) {
                  <iframe class="video" [src]="src" title="Vidéo de démonstration" loading="lazy" referrerpolicy="strict-origin-when-cross-origin"
                    allow="encrypted-media; picture-in-picture; fullscreen" allowfullscreen></iframe>
                }
                <a mat-button [href]="e.videoUrl" target="_blank" rel="noopener noreferrer"><mat-icon svgIcon="open_in_new" />Ouvrir la vidéo</a>
              </section>
            }
          </div>

          <aside class="side">
            <section class="lo-panel" aria-labelledby="muscles">
              <h2 id="muscles"><mat-icon svgIcon="accessibility_new" />Muscles</h2>
              @if (e.primaryMuscles.length) {
                <div class="muscles">
                  <app-muscle-map [primary]="e.primaryMuscles" [secondary]="e.secondaryMuscles" (muscle)="openMuscle($event)" />
                  <div class="muscle-text">
                    <p><i class="swatch primary"></i>Principaux<br /><strong>{{ names(e.primaryMuscles) }}</strong></p>
                    @if (e.secondaryMuscles.length) { <p><i class="swatch secondary"></i>Secondaires<br />{{ names(e.secondaryMuscles) }}</p> }
                    <span class="lo-help">Touche un muscle pour voir ses exercices.</span>
                  </div>
                </div>
              } @else {
                <p class="lo-empty">{{ e.shared ? 'Muscles non renseignés.' : 'Muscles à renseigner : modifie l’exercice, ou demande à Claude de compléter sa fiche.' }}</p>
              }
            </section>
            @if (easier() || harder()) {
              <section class="lo-panel" aria-labelledby="variants">
                <h2 id="variants"><mat-icon svgIcon="swap_vert" />Variantes</h2>
                <div class="lo-list">
                  @for (v of variants(); track v.exercise.id) {
                    <a class="lo-row-main" [routerLink]="['/sports/exercise', v.exercise.id]">
                      <app-exercise-image [exerciseId]="v.exercise.id" [hasImage]="v.exercise.hasImage" [size]="44" />
                      <span class="lo-row-text"><span class="lo-row-sub">{{ v.label }}</span><span class="lo-row-title">{{ v.exercise.name }}</span></span>
                    </a>
                  }
                </div>
              </section>
            }
            <section class="lo-panel" aria-labelledby="routines">
              <h2 id="routines"><mat-icon svgIcon="repeat" />Dans les routines</h2>
              @for (r of usedIn(); track r.routine.id) {
                <a class="routine" [routerLink]="['/sports/routine', r.routine.id]"><strong>{{ r.routine.name }}</strong><span class="lo-muted">{{ r.target }}</span></a>
              } @empty { <p class="lo-muted">Dans aucune routine.</p> }
            </section>
          </aside>
        </div>
      }
    </div>
  `,
  styles: [`
    .head { display: flex; align-items: center; gap: 8px; }
    .head .lo-page-title { flex: 1; }
    .head .favorite { color: var(--mat-sys-primary); }
    .columns { display: grid; grid-template-columns: minmax(0, 1fr) minmax(280px, 360px); gap: 16px; align-items: start; }
    .main, .side { display: flex; flex-direction: column; gap: 12px; min-width: 0; }
    .gallery { display: flex; flex-direction: column; gap: 8px; align-items: flex-start; }
    .frame { position: relative; width: 100%; aspect-ratio: 4 / 3; max-height: 420px; border-radius: 16px; overflow: hidden; background: var(--mat-sys-surface-container-high); }
    .frame app-exercise-image { width: 100% !important; height: 100%; }
    .frame.empty { display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 6px; color: var(--mat-sys-on-surface-variant); }
    .caption { position: absolute; left: 10px; bottom: 10px; padding: 2px 10px; border-radius: 8px; background: color-mix(in srgb, var(--mat-sys-surface) 88%, transparent); font: var(--mat-sys-body-medium); }
    .nav { position: absolute; top: 50%; translate: 0 -50%; background: color-mix(in srgb, var(--mat-sys-surface) 85%, transparent); }
    .prev { left: 8px; } .next { right: 8px; }
    .thumbs { display: flex; gap: 8px; flex-wrap: wrap; }
    .thumb { padding: 0; border: 2px solid transparent; border-radius: 10px; background: none; cursor: pointer; overflow: hidden; }
    .thumb.is-on { border-color: var(--mat-sys-primary); }
    .tags, .actions { display: flex; flex-wrap: wrap; gap: 6px; }
    .tags .lo-tag { display: inline-flex; align-items: center; gap: 4px; }
    .tags mat-icon { width: 16px; height: 16px; }
    .actions { gap: 8px; }
    .lo-panel h2 { display: flex; align-items: center; gap: 8px; margin: 0 0 8px; font: var(--mat-sys-title-small); }
    .lo-panel h2 mat-icon { width: 20px; height: 20px; color: var(--mat-sys-primary); }
    .lo-panel ul, .lo-panel ol { margin: 0; padding-left: 20px; }
    .lo-panel li { margin: 3px 0; }
    .lo-panel p { margin: 0; }
    .aliases { display: flex; flex-wrap: wrap; gap: 6px; margin-top: 4px; }
    .rx { display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr)); gap: 12px; margin: 0; }
    .rx div { border: 1px solid var(--mat-sys-outline-variant); border-radius: 12px; padding: 10px 12px; }
    .rx dt { font: var(--mat-sys-title-small); color: var(--mat-sys-primary); }
    .rx dd { margin: 4px 0 0; }
    .precautions { background: var(--mat-sys-error-container); color: var(--mat-sys-on-error-container); }
    .precautions h2 mat-icon { color: inherit; }
    .home { display: flex; gap: 8px; align-items: flex-start; }
    .video { display: block; width: 100%; aspect-ratio: 16 / 9; border: 0; border-radius: 12px; margin-bottom: 4px; }
    .muscles { display: grid; grid-template-columns: minmax(0, 170px) minmax(0, 1fr); gap: 12px; align-items: start; --muscle-map-height: 200px; }
    .muscle-text { display: flex; flex-direction: column; gap: 8px; font: var(--mat-sys-body-medium); }
    .swatch { display: inline-block; width: 12px; height: 12px; margin-right: 4px; border-radius: 3px; vertical-align: -1px; }
    .swatch.primary { background: var(--mat-sys-primary); }
    .swatch.secondary { background: var(--mat-sys-primary-container); }
    .routine { display: flex; justify-content: space-between; gap: 8px; padding: 8px 0; color: inherit; text-decoration: none; }
    .routine + .routine { border-top: 1px solid var(--mat-sys-outline-variant); }
    @media (max-width: 900px) { .columns { grid-template-columns: minmax(0, 1fr); } }
  `],
})
export class SportExercisePageComponent implements OnInit {
  private readonly api = inject(SportsApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  private readonly route = inject(ActivatedRoute)
  private readonly sanitizer = inject(DomSanitizer)
  readonly error = signal('')
  readonly exercise = signal<ExerciseDto | null>(null)
  readonly library = signal<ExerciseDto[]>([])
  readonly routines = signal<RoutineDto[]>([])
  readonly index = signal(0)
  readonly photo = computed(() => {
    const photos = this.exercise()?.photos ?? []
    return photos.length ? photos[Math.min(this.index(), photos.length - 1)] : null
  })
  readonly summary = computed(() => { const e = this.exercise(); return e ? exerciseSummary(e) : '' })
  readonly tags = computed(() => { const e = this.exercise(); return e ? cardTags(e) : [] })
  readonly where = computed(() => { const e = this.exercise(); return e ? whereLabel(e) : '' })
  readonly indications = computed(() => textLines(this.exercise()?.indications))
  readonly precautions = computed(() => textLines(this.exercise()?.precautions))
  readonly steps = computed(() => textLines(this.exercise()?.instructions))
  readonly embed = computed(() => {
    const src = youtubeEmbed(this.exercise()?.videoUrl)
    // Only a youtube-nocookie.com embed address built by youtubeEmbed reaches the iframe.
    return src ? this.sanitizer.bypassSecurityTrustResourceUrl(src) : null
  })
  readonly easier = computed(() => this.library().find(e => e.id === this.exercise()?.easierExerciseId) ?? null)
  readonly harder = computed(() => this.library().find(e => e.id === this.exercise()?.harderExerciseId) ?? null)
  readonly variants = computed(() => [
    ...(this.easier() ? [{ label: 'Plus facile', exercise: this.easier()! }] : []),
    ...(this.harder() ? [{ label: 'Plus difficile', exercise: this.harder()! }] : []),
  ])
  readonly usedIn = computed(() => {
    const id = this.exercise()?.id
    return this.routines().flatMap(routine => {
      const line = routine.lines.find(l => l.exerciseId === id)
      return line ? [{ routine, target: targetText(line) }] : []
    })
  })

  ngOnInit(): void {
    this.route.paramMap.subscribe(params => { this.index.set(0); void this.load(params.get('id') ?? '') })
  }

  names(muscles: readonly string[]): string { return muscles.map(m => MUSCLES[m] ?? m).join(', ') }
  step(direction: 1 | -1): void {
    const count = this.exercise()?.photos.length ?? 0
    if (count) this.index.set((this.index() + direction + count) % count)
  }
  openMuscle(muscle: string): void { void this.router.navigate(['/sports/exercises'], { queryParams: { muscles: muscle } }) }

  async edit(): Promise<void> {
    const e = this.exercise()
    if (!e) return
    const result = await firstValueFrom(openEditor<ExerciseDialogComponent, ExerciseDto | null, ExerciseDialogResult>(
      this.dialog, ExerciseDialogComponent, e).afterClosed())
    if (!result) return
    this.snack.open(result.message, undefined, { duration: 4000 })
    await this.load(e.id)
  }

  async photos(): Promise<void> {
    const e = this.exercise()
    if (!e) return
    await firstValueFrom(openEditor(this.dialog, ExercisePhotosDialogComponent, e).afterClosed())
    await this.load(e.id)
  }

  async log(): Promise<void> {
    const e = this.exercise()
    if (!e) return
    const done = await firstValueFrom(openEditor<ExerciseLogDialogComponent, ExerciseDto, ExerciseCompletionDto>(
      this.dialog, ExerciseLogDialogComponent, e).afterClosed())
    if (done) this.snack.open(`« ${e.name} » noté ; il compte dans sa progression`, undefined, { duration: 4000 })
  }

  async toggleFavorite(): Promise<void> {
    const e = this.exercise()
    if (!e) return
    this.exercise.set({ ...e, favorite: !e.favorite })
    try {
      await firstValueFrom(this.api.setExerciseFavorite(e.id, !e.favorite))
    } catch (error) {
      this.exercise.set(e)
      this.snack.open(apiErrorMessage(error), undefined, { duration: 4000 })
    }
  }

  async addToRoutine(): Promise<void> {
    const e = this.exercise()
    if (!e) return
    const routine = await firstValueFrom(openEditor<ExerciseRoutineDialogComponent, ExerciseDto, RoutineDto>(
      this.dialog, ExerciseRoutineDialogComponent, e).afterClosed())
    if (!routine) return
    this.snack.open(`Ajouté à « ${routine.name} », dès aujourd’hui`, undefined, { duration: 4000 })
    this.routines.set(this.routines().map(r => r.id === routine.id ? routine : r))
  }

  private async load(id: string): Promise<void> {
    try {
      const [exercise, library, reports] = await Promise.all([firstValueFrom(this.api.exercise(id)), firstValueFrom(this.api.exercises(true)),
        firstValueFrom(this.api.routines())])
      // A variant may be a shared exercise the household does not use yet.
      const missing = [exercise.easierExerciseId, exercise.harderExerciseId].filter((v): v is string => !!v && !library.some(e => e.id === v))
      const variants = await Promise.all(missing.map(v => firstValueFrom(this.api.exercise(v)).catch(() => null)))
      this.library.set([...library, ...variants.filter((v): v is ExerciseDto => v !== null)])
      this.routines.set(reports.map(report => report.routine))
      this.exercise.set(exercise)
      this.error.set('')
    } catch (error) {
      this.error.set(apiErrorMessage(error))
    }
  }
}
