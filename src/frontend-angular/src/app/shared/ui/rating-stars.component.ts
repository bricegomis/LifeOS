import { Component, computed, input, output, signal } from '@angular/core'
import { MatIconModule } from '@angular/material/icon'

/**
 * A rating 0 to 10 changed in one click on ten stars: the star n gives n/10, the current star again removes the rating.
 * 0 is a rating (ADR 0022, 0025) and stays chosen in the window of the reading or viewing.
 */
@Component({
  selector: 'app-rating-stars',
  standalone: true,
  imports: [MatIconModule],
  template: `
    <div class="stars" role="group" [attr.aria-label]="label()" (mouseleave)="hover.set(null)">
      @for (n of stars; track n) {
        <button type="button" class="star" [class.is-on]="n <= shown()" [disabled]="disabled()"
          [attr.aria-pressed]="value() === n" [attr.aria-label]="value() === n ? 'Retirer la note ' + n + ' sur 10' : 'Noter ' + n + ' sur 10'"
          (mouseenter)="hover.set(n)" (focus)="hover.set(n)" (blur)="hover.set(null)" (click)="pick(n)">
          <mat-icon [svgIcon]="n <= shown() ? 'star_fill' : 'star'" />
        </button>
      }
      <span class="value" aria-hidden="true">{{ text() }}</span>
    </div>
  `,
  styles: [`
    .stars { display: inline-flex; flex-wrap: wrap; align-items: center; gap: 0; }
    .star {
      display: inline-flex; width: 30px; height: 40px; align-items: center; justify-content: center; padding: 0; border: 0;
      border-radius: 8px; background: transparent; color: var(--mat-sys-outline); cursor: pointer;
    }
    .star.is-on { color: var(--mat-sys-primary); }
    .star:disabled { cursor: default; opacity: .6; }
    .star:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; }
    .star mat-icon { width: 24px; height: 24px; }
    .value { margin-left: 8px; font: var(--mat-sys-title-medium); font-weight: 700; white-space: nowrap; }
  `],
})
export class RatingStarsComponent {
  readonly value = input<number | null>(null)
  readonly disabled = input(false)
  /** The new rating, or null when the current one is removed. */
  readonly rate = output<number | null>()
  readonly stars = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10]
  readonly hover = signal<number | null>(null)
  readonly shown = computed(() => this.hover() ?? this.value() ?? 0)
  readonly text = computed(() => { const v = this.hover() ?? this.value(); return v === null ? 'Non noté' : `${v}/10` })
  readonly label = computed(() => { const v = this.value(); return v === null ? 'Note sur 10 : non noté' : `Note sur 10 : ${v}` })

  pick(n: number): void {
    this.hover.set(null)
    this.rate.emit(this.value() === n ? null : n)
  }
}
