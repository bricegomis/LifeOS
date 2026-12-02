import { Component, computed, input, output } from '@angular/core'
import { BACK_PATHS, FRONT_PATHS } from './exercise-muscle-paths'
import { heatLevel, MUSCLES, muscleOfPath } from './exercise-muscles'

interface Region { id: string, d: string, muscle: string | null }

const regions = (paths: readonly (readonly [string, string])[]): Region[] =>
  paths.map(([id, d]) => ({ id, d, muscle: muscleOfPath(id) }))
const FRONT = regions(FRONT_PATHS)
const BACK = regions(BACK_PATHS)

/**
 * Front and back silhouettes with the 36 muscles (ADR 0028). Each muscle is coloured by `selected`, then by its
 * role (`primary` / `secondary` on a card), then by this week's `heat`; touching one emits its code. Both sides of a
 * muscle light up together. With `readonly`, muscles are not focusable (a decorative card).
 */
@Component({
  selector: 'app-muscle-map',
  standalone: true,
  template: `
    @for (view of views; track view.label) {
      <figure>
        <svg [attr.viewBox]="view.box" role="group" [attr.aria-label]="'Silhouette ' + view.label">
          @for (region of view.regions; track region.id) {
            @if (region.muscle; as muscle) {
              <path [attr.d]="region.d" class="muscle" [class]="'muscle ' + state(muscle)"
                [attr.tabindex]="interactive() && region.id.endsWith('-right') ? -1 : interactive() ? 0 : null"
                [attr.role]="interactive() ? 'button' : null" [attr.aria-pressed]="interactive() ? selected().includes(muscle) : null"
                [attr.aria-label]="interactive() && !region.id.endsWith('-right') ? label(muscle) : null"
                (click)="pick(muscle)" (keydown.enter)="pick(muscle)" (keydown.space)="$event.preventDefault(); pick(muscle)">
                <title>{{ label(muscle) }}</title>
              </path>
            } @else {
              <path [attr.d]="region.d" class="body" aria-hidden="true" />
            }
          }
        </svg>
        <figcaption>{{ view.label }}</figcaption>
      </figure>
    }
  `,
  styles: [`
    :host { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; }
    figure { margin: 0; text-align: center; min-width: 0; }
    svg { display: block; width: 100%; max-height: var(--muscle-map-height, 320px); }
    figcaption { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
    .body { fill: var(--mat-sys-surface-container); }
    .muscle { fill: var(--mat-sys-surface-container-highest); stroke: var(--mat-sys-surface); stroke-width: .22; transition: fill .15s; }
    :host(.is-interactive) .muscle { cursor: pointer; }
    :host(.is-interactive) .muscle:hover { fill: color-mix(in srgb, var(--mat-sys-primary) 35%, var(--mat-sys-surface-container-highest)); }
    .muscle:focus-visible { outline: none; stroke: var(--mat-sys-primary); stroke-width: .6; }
    .heat-1 { fill: var(--mat-sys-tertiary-container); }
    .heat-2 { fill: color-mix(in srgb, var(--mat-sys-tertiary) 35%, var(--mat-sys-tertiary-container)); }
    .heat-3 { fill: color-mix(in srgb, var(--mat-sys-tertiary) 70%, var(--mat-sys-tertiary-container)); }
    .heat-4 { fill: var(--mat-sys-tertiary); }
    .secondary { fill: var(--mat-sys-primary-container); }
    .primary, .selected { fill: var(--mat-sys-primary); }
    :host(.is-interactive) .selected:hover { fill: var(--mat-sys-primary); }
  `],
  host: { '[class.is-interactive]': 'interactive()' },
})
export class MuscleMapComponent {
  readonly selected = input<string[]>([])
  readonly primary = input<string[]>([])
  readonly secondary = input<string[]>([])
  /** Sets this week per muscle; omitted, no heat is shown. */
  readonly heat = input<Readonly<Record<string, number>> | null>(null)
  readonly interactive = input(true)
  readonly muscle = output<string>()

  readonly views = [
    { label: 'de face', box: '0 0 35 93', regions: FRONT },
    { label: 'de dos', box: '37 0 35 93', regions: BACK },
  ]
  private readonly sets = computed(() => ({
    selected: new Set(this.selected()), primary: new Set(this.primary()), secondary: new Set(this.secondary()),
  }))

  state(muscle: string): string {
    const { selected, primary, secondary } = this.sets()
    if (selected.has(muscle)) return 'selected'
    if (primary.has(muscle)) return 'primary'
    if (secondary.has(muscle)) return 'secondary'
    const heat = this.heat()
    return heat ? `heat-${heatLevel(heat[muscle] ?? 0)}` : ''
  }

  label(muscle: string): string {
    const heat = this.heat()
    const sets = heat ? heat[muscle] ?? 0 : null
    return MUSCLES[muscle] + (sets === null ? '' : ` : ${String(sets).replace('.', ',')} série${sets >= 2 ? 's' : ''} sur 7 jours`)
  }

  pick(muscle: string): void { if (this.interactive()) this.muscle.emit(muscle) }
}
