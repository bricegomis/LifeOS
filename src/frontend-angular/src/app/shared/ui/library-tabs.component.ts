import { Component, input, model } from '@angular/core'
import { ActiveInViewDirective } from './active-in-view.directive'

/**
 * The state tabs of a library page (ADR 0041) with their counts: « Tous » first, « Suggérés » with a badge while Claude's
 * suggestions wait. The row scrolls sideways on the phone and keeps the active tab in view.
 */
@Component({
  selector: 'app-library-tabs',
  standalone: true,
  imports: [ActiveInViewDirective],
  template: `
    <div class="tabs" loActiveInView role="group" aria-label="État">
      @for (t of tabs(); track t.value) {
        <button type="button" class="tab" [class.is-on]="tab() === t.value" [attr.aria-pressed]="tab() === t.value" (click)="tab.set(t.value)">
          {{ t.label }}
          @if (t.value === 'suggested' && counts()[t.value]) { <span class="badge-count">{{ counts()[t.value] }}</span> }
          @else { <span class="tab-count">{{ counts()[t.value] }}</span> }
        </button>
      }
    </div>
  `,
  styles: [`
    :host { display: block; min-width: 0; }
    .tabs { display: flex; gap: 4px; overflow-x: auto; border-bottom: 1px solid var(--mat-sys-outline-variant); scrollbar-width: none; }
    .tab {
      display: inline-flex; flex: 0 0 auto; align-items: center; gap: 6px; min-height: 48px; padding: 0 14px; border: 0;
      border-bottom: 3px solid transparent; background: transparent; color: var(--mat-sys-on-surface); font: var(--mat-sys-title-small);
      cursor: pointer; white-space: nowrap;
    }
    .tab.is-on { border-bottom-color: var(--mat-sys-primary); color: var(--mat-sys-primary); }
    .tab:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; }
    .tab-count { color: var(--mat-sys-on-surface-variant); font-weight: 400; }
    .badge-count {
      display: inline-flex; min-width: 20px; height: 20px; box-sizing: border-box; align-items: center; justify-content: center; padding: 0 6px;
      border-radius: 10px; background: var(--mat-sys-primary); color: var(--mat-sys-on-primary); font: var(--mat-sys-label-small); font-weight: 700;
    }
  `],
})
export class LibraryTabsComponent<T extends string> {
  readonly tabs = input.required<{ value: T, label: string }[]>()
  readonly counts = input.required<Record<T, number>>()
  readonly tab = model.required<T>()
}
