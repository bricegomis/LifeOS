import { Component, input } from '@angular/core'
import { MatIconModule } from '@angular/material/icon'
import { RouterLink } from '@angular/router'

/** One card of the home page (ADR 0021): a title above a plain surface, without borders. The title may open the module's page. */
@Component({
  selector: 'app-day-card',
  standalone: true,
  imports: [MatIconModule, RouterLink],
  template: `
    <section [attr.aria-label]="heading()">
      <h2>@if (link()) { <a [routerLink]="link()">{{ heading() }}<mat-icon svgIcon="chevron_right" /></a> } @else { {{ heading() }} }</h2>
      <div class="card" [class.is-warm]="warm()"><ng-content /></div>
    </section>
  `,
  styles: [`
    :host { display: block; }
    section { display: flex; flex-direction: column; gap: 8px; }
    h2 { margin: 0; padding: 0 4px; font: var(--mat-sys-title-medium); font-size: 17px; font-weight: 600; }
    h2 a { display: inline-flex; align-items: center; color: inherit; }
    h2 mat-icon { width: 20px; height: 20px; color: var(--mat-sys-on-surface-variant); }
    .card {
      --lo-row-surface: light-dark(var(--mat-sys-surface-container-lowest), var(--mat-sys-surface-container));
      overflow: hidden; border-radius: 20px; background: var(--lo-row-surface);
    }
    .card.is-warm {
      --lo-row-surface: color-mix(in srgb, var(--mat-sys-tertiary-container) 45%, light-dark(var(--mat-sys-surface-container-lowest), var(--mat-sys-surface-container)));
      --lo-row-late: light-dark(var(--mat-sys-on-tertiary-container), var(--mat-sys-tertiary));
    }
  `],
})
export class DayCardComponent {
  readonly heading = input.required<string>()
  readonly link = input<string>()
  /** The warm tint of what is late or waits for an answer. */
  readonly warm = input(false)
}
