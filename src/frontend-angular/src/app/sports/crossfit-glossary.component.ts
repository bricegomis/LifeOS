import { ChangeDetectionStrategy, Component, computed, output, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { SearchFieldComponent } from '@/app/shared/ui/search-field.component'
import { filterGlossary, GLOSSARY_CATEGORIES, type GlossaryCategory } from './crossfit-glossary'

/**
 * CrossFit glossary (ADR 0040): the terms and acronyms of a WOD board, searchable, by category. A movement acronym
 * asks the exercises page to search it.
 */
@Component({
  selector: 'app-crossfit-glossary',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, SearchFieldComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="lo-panel" aria-labelledby="glossary-title">
      <h2 id="glossary-title">Glossaire CrossFit</h2>
      <app-search-field label="Chercher un terme du glossaire" placeholder="AMRAP, Rx, T2B…" [(query)]="query" />
      <div class="lo-chips" role="group" aria-label="Catégories">
        <button type="button" class="lo-filter-chip" [class.is-on]="!category()" [attr.aria-pressed]="!category()" (click)="category.set('')">Tous</button>
        @for (c of categories; track c.value) {
          <button type="button" class="lo-filter-chip" [class.is-on]="category() === c.value" [attr.aria-pressed]="category() === c.value"
            (click)="category.set(category() === c.value ? '' : c.value)">{{ c.label }}</button>
        }
      </div>
      @for (g of entries(); track g.term) {
        <div class="entry">
          <span class="term">{{ g.term }}</span>
          <div>
            <strong>{{ g.meaning }}</strong>
            <div class="lo-muted">{{ g.english }} · {{ labelOf(g.category) }}</div>
            @if (g.movement) {
              <button mat-button type="button" (click)="searchMovement.emit(g.movement)"><mat-icon svgIcon="search" />Voir les exercices {{ g.term }}</button>
            }
          </div>
        </div>
      } @empty {
        <p class="lo-empty">Aucun terme ne correspond.</p>
      }
    </section>
  `,
  styles: `
    .entry { display: grid; grid-template-columns: 88px 1fr; gap: 12px; padding: 12px 0; border-top: 1px solid var(--mat-sys-outline-variant); }
    .term { font: var(--mat-sys-headline-small); color: var(--mat-sys-primary); overflow-wrap: anywhere; }
    .lo-chips { display: flex; flex-wrap: wrap; gap: 6px; margin: 12px 0; }
  `,
})
export class CrossfitGlossaryComponent {
  /** A movement acronym to search on the exercises page. */
  readonly searchMovement = output<string>()
  readonly query = signal('')
  readonly category = signal<GlossaryCategory | ''>('')
  readonly categories = (Object.entries(GLOSSARY_CATEGORIES) as [GlossaryCategory, string][]).map(([value, label]) => ({ value, label }))
  readonly entries = computed(() => filterGlossary(this.query(), this.category()))
  labelOf(category: GlossaryCategory): string { return GLOSSARY_CATEGORIES[category] }
}
