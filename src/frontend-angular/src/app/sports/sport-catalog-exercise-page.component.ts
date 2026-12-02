import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { CatalogPhotoComponent } from './catalog-photo.component'
import { cardTags, MUSCLES, textLines, whereLabel } from './exercise-muscles'
import { MuscleMapComponent } from './muscle-map.component'
import { measureLabel } from './routine-format'
import { SportsApiService } from './sports-api.service'
import type { CatalogExerciseDto } from './sports.models'

/**
 * One exercise of the shared catalogue (ADR 0028), read-only: its two photos, tags, muscles and steps. « Ajouter à ma
 * bibliothèque » copies it (photos included) and opens the copy, which can then be changed, done and put in a routine.
 */
@Component({
  selector: 'app-sport-catalog-exercise-page',
  standalone: true,
  imports: [CatalogPhotoComponent, MatButtonModule, MatIconModule, MuscleMapComponent, RouterLink, SkeletonComponent],
  template: `
    <div class="lo-page">
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if (exercise(); as e) {
        <header class="head">
          <a mat-icon-button class="lo-back-link lo-desktop-only" routerLink="/sports/exercises" [queryParams]="{ tab: 'catalog' }"
            aria-label="Retour au catalogue"><mat-icon svgIcon="arrow_back" /></a>
          <div class="lo-page-title">
            <h1>{{ e.name }}</h1>
            <span class="lo-muted">Catalogue libre · {{ measureLabel(e.measure) }}</span>
          </div>
        </header>
        <div class="columns">
          <div class="main">
            <div class="photos" [class.two]="e.photos > 1">
              @for (i of photoIndexes(); track i) {
                <figure>
                  <div class="frame"><app-catalog-photo [catalogId]="e.id" [index]="i" [count]="e.photos" [fill]="true" [alt]="e.name + ', ' + captions[i]" /></div>
                  <figcaption>{{ captions[i] }}</figcaption>
                </figure>
              }
            </div>
            <div class="tags">
              @for (tag of tags(); track tag) { <span class="lo-tag">{{ tag }}</span> }
              <span class="lo-tag"><mat-icon [svgIcon]="e.atHome ? 'home' : 'exercise'" />{{ where() }}</span>
            </div>
            <div class="actions">
              @if (e.libraryExerciseId) {
                <a mat-flat-button [routerLink]="['/sports/exercise', e.libraryExerciseId]"><mat-icon svgIcon="check" />Dans ta bibliothèque</a>
              } @else {
                <button mat-flat-button type="button" [disabled]="copying()" (click)="copy(e)"><mat-icon svgIcon="add" />Ajouter à ma bibliothèque</button>
              }
            </div>
            <section class="lo-panel" aria-labelledby="steps">
              <h2 id="steps"><mat-icon svgIcon="format_list_numbered" />Consigne</h2>
              <ol>@for (line of steps(); track $index) { <li>{{ line }}</li> }</ol>
            </section>
            <p class="lo-help">Copiée dans ta bibliothèque, la fiche devient modifiable : indications, précautions, variantes, vidéo. Claude peut la compléter.</p>
          </div>
          <aside class="lo-panel" aria-labelledby="muscles">
            <h2 id="muscles"><mat-icon svgIcon="accessibility_new" />Muscles</h2>
            <div class="muscles">
              <app-muscle-map [primary]="e.primaryMuscles" [secondary]="e.secondaryMuscles" [interactive]="false" />
              <div class="muscle-text">
                <p><i class="swatch primary"></i>Principaux<br /><strong>{{ names(e.primaryMuscles) }}</strong></p>
                @if (e.secondaryMuscles.length) { <p><i class="swatch secondary"></i>Secondaires<br />{{ names(e.secondaryMuscles) }}</p> }
              </div>
            </div>
          </aside>
        </div>
      } @else if (!error()) {
        <app-skeleton variant="page" />
      }
    </div>
  `,
  styles: [`
    .head { display: flex; align-items: center; gap: 8px; }
    .columns { display: grid; grid-template-columns: minmax(0, 1fr) minmax(260px, 340px); gap: 16px; align-items: start; }
    .main { display: flex; flex-direction: column; gap: 12px; min-width: 0; }
    .photos { display: grid; gap: 8px; }
    .photos.two { grid-template-columns: 1fr 1fr; }
    figure { margin: 0; }
    .frame { aspect-ratio: 4 / 3; border-radius: 12px; overflow: hidden; background: var(--mat-sys-surface-container-high); }
    figcaption { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); margin-top: 4px; }
    .tags, .actions { display: flex; flex-wrap: wrap; gap: 6px; }
    .tags .lo-tag { display: inline-flex; align-items: center; gap: 4px; }
    .tags mat-icon { width: 16px; height: 16px; }
    .lo-panel h2 { display: flex; align-items: center; gap: 8px; margin: 0 0 8px; font: var(--mat-sys-title-small); }
    .lo-panel h2 mat-icon { width: 20px; height: 20px; color: var(--mat-sys-primary); }
    ol { margin: 0; padding-left: 20px; }
    li { margin: 3px 0; }
    .muscles { display: grid; grid-template-columns: minmax(0, 160px) minmax(0, 1fr); gap: 12px; --muscle-map-height: 200px; }
    .muscle-text p { margin: 0 0 8px; font: var(--mat-sys-body-medium); }
    .swatch { display: inline-block; width: 12px; height: 12px; margin-right: 4px; border-radius: 3px; vertical-align: -1px; }
    .swatch.primary { background: var(--mat-sys-primary); }
    .swatch.secondary { background: var(--mat-sys-primary-container); }
    @media (max-width: 900px) { .columns { grid-template-columns: minmax(0, 1fr); } }
  `],
})
export class SportCatalogExercisePageComponent implements OnInit {
  private readonly api = inject(SportsApiService)
  private readonly route = inject(ActivatedRoute)
  private readonly router = inject(Router)
  private readonly snack = inject(MatSnackBar)
  readonly measureLabel = measureLabel
  readonly captions = ['Départ', 'Arrivée']
  readonly error = signal('')
  readonly copying = signal(false)
  readonly exercise = signal<CatalogExerciseDto | null>(null)
  readonly photoIndexes = computed(() => Array.from({ length: Math.min(this.exercise()?.photos ?? 0, 2) }, (_, i) => i))
  readonly tags = computed(() => { const e = this.exercise(); return e ? cardTags(e) : [] })
  readonly where = computed(() => { const e = this.exercise(); return e ? whereLabel(e) : '' })
  readonly steps = computed(() => textLines(this.exercise()?.instructions))

  async ngOnInit(): Promise<void> {
    try { this.exercise.set(await firstValueFrom(this.api.catalogExercise(this.route.snapshot.paramMap.get('id') ?? ''))) }
    catch (error) { this.error.set(apiErrorMessage(error)) }
  }

  names(muscles: readonly string[]): string { return muscles.map(m => MUSCLES[m] ?? m).join(', ') }

  async copy(e: CatalogExerciseDto): Promise<void> {
    this.copying.set(true)
    try {
      const copy = await firstValueFrom(this.api.copyCatalogExercise(e.id))
      this.snack.open(`« ${copy.name} » ajouté à ta bibliothèque`, undefined, { duration: 4000 })
      await this.router.navigate(['/sports/exercise', copy.id])
    } catch (error) {
      this.error.set(apiErrorMessage(error))
      this.copying.set(false)
    }
  }
}
