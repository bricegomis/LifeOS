import { Component, ElementRef, input, model, viewChild } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'

/**
 * The LifeOS search bar (ADR 0016): the rounded field on top of every list page, `app-list-page` included,
 * so every list searches with the same field, with a cross that empties it. `label` names what is searched for screen readers.
 */
@Component({
  selector: 'app-search-field',
  standalone: true,
  imports: [MatButtonModule, MatIconModule],
  template: `
    <div class="lo-search">
      <mat-icon svgIcon="search" />
      <input #field type="search" [attr.placeholder]="placeholder()" [attr.aria-label]="label()"
        [value]="query()" (input)="query.set($any($event.target).value)" />
      @if (query()) { <button mat-icon-button type="button" aria-label="Effacer la recherche" (click)="clear()"><mat-icon svgIcon="close" /></button> }
    </div>
  `,
  styles: [`
    :host { display: flex; min-width: 0; flex: 1 1 260px; }
    .lo-search { flex: 1 1 auto; }
    .lo-search button { flex: 0 0 auto; margin-right: -8px; }
    /* Our cross, in every browser: the native one would double it. */
    input::-webkit-search-cancel-button { display: none; }
  `],
})
export class SearchFieldComponent {
  readonly query = model('')
  readonly label = input.required<string>()
  readonly placeholder = input('Rechercher')
  private readonly field = viewChild.required<ElementRef<HTMLInputElement>>('field')

  /** Stays in the field, ready for the next search. */
  clear(): void {
    this.query.set('')
    this.field().nativeElement.focus()
  }
}
