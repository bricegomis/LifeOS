import { Component, input, model, signal } from '@angular/core'
import { MatButtonToggleModule } from '@angular/material/button-toggle'
import { MatIconModule } from '@angular/material/icon'

/**
 * The filter bar of a library page (ADR 0041): the domain's chips, projected as `lo-chips` groups, then the sort and the two
 * views. On the phone the chips and the sort fold behind « Filtres et tri », with the number in use.
 */
@Component({
  selector: 'app-library-filters',
  standalone: true,
  imports: [MatButtonToggleModule, MatIconModule],
  template: `
    @if (sorts().length) {
      <button type="button" class="lo-filter-chip lo-phone-only" [class.is-on]="active() > 0" [attr.aria-expanded]="open()" (click)="open.set(!open())">
        <mat-icon svgIcon="tune" />Filtres et tri{{ active() ? ' · ' + active() : '' }}</button>
      <div class="lo-filter-groups" [class.is-open]="open()">
        <ng-content />
        <div class="lo-chips" role="group" aria-label="Trier par">
          <mat-icon svgIcon="sort" class="lo-group-icon" title="Trier par" aria-hidden="true" />
          @for (s of sorts(); track s.key) {
            <button type="button" class="lo-filter-chip" [class.is-on]="sort() === s.key" [attr.aria-pressed]="sort() === s.key" (click)="sort.set(s.key)">{{ s.label }}</button>
          }
        </div>
      </div>
    }
    <mat-button-toggle-group class="view" [value]="view()" (change)="view.set($event.value)" aria-label="Affichage" hideSingleSelectionIndicator>
      <mat-button-toggle value="grid" [aria-label]="gridLabel()" [title]="gridLabel()"><mat-icon svgIcon="grid_view" /></mat-button-toggle>
      <mat-button-toggle [value]="listView()" [aria-label]="listLabel()" [title]="listLabel()"><mat-icon [svgIcon]="listView() === 'table' ? 'table_rows' : 'view_list'" /></mat-button-toggle>
    </mat-button-toggle-group>
  `,
  styles: [`
    :host { display: flex; flex-wrap: wrap; align-items: flex-start; gap: 12px 16px; }
    .view { flex: 0 0 auto; margin-left: auto; }
    @media (max-width: 760px) { :host { align-items: center; } }
  `],
})
export class LibraryFiltersComponent<V extends 'grid' | 'list' | 'table'> {
  /** How many filters are in use, a sort other than the first one included. */
  readonly active = input(0)
  /** The sorts, the usual one first; empty: only the two views show. */
  readonly sorts = input.required<{ key: string, label: string }[]>()
  readonly sort = model.required<string>()
  readonly view = model.required<V>()
  readonly gridLabel = input.required<string>()
  readonly listLabel = input('Liste')
  readonly listView = input<'list' | 'table'>('list')
  readonly open = signal(false)
}
