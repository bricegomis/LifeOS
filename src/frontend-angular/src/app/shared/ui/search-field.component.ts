import { Component, input, model } from '@angular/core'
import { MatIconModule } from '@angular/material/icon'

/**
 * The LifeOS search bar (ADR 0016): the rounded field on top of every list page, `app-list-page` included,
 * so every list searches with the same field. `label` names what is searched for screen readers.
 */
@Component({
  selector: 'app-search-field',
  standalone: true,
  imports: [MatIconModule],
  template: `
    <label class="lo-search">
      <mat-icon svgIcon="search" />
      <input type="search" [attr.placeholder]="placeholder()" [attr.aria-label]="label()"
        [value]="query()" (input)="query.set($any($event.target).value)" />
    </label>
  `,
  styles: [`
    :host { display: flex; min-width: 0; flex: 1 1 260px; }
    .lo-search { flex: 1 1 auto; }
  `],
})
export class SearchFieldComponent {
  readonly query = model('')
  readonly label = input.required<string>()
  readonly placeholder = input('Rechercher')
}
