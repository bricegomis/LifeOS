import { BreakpointObserver } from '@angular/cdk/layout'
import { Component, inject, input } from '@angular/core'
import { toSignal } from '@angular/core/rxjs-interop'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { MatMenuModule } from '@angular/material/menu'
import { map } from 'rxjs'
import { HANDSET_QUERY } from './breakpoints'

/** One way to add something on a page. */
export interface AddAction { label: string, icon: string, disabled?: boolean, run: () => void }

/**
 * The phone's floating + (ADR 0016): it adds at once when the page has one way to add, and opens a small menu when it has
 * several (a price or a product, an operation or a bank statement). Nothing on the computer, whose page head has the buttons.
 */
@Component({
  selector: 'app-add-button',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, MatMenuModule],
  template: `
    @if (handset()) {
      @if (actions().length === 1) {
        @let only = actions()[0]!;
        <button mat-fab type="button" class="lo-fab" [disabled]="only.disabled ?? false" (click)="only.run()" [attr.aria-label]="only.label" [attr.title]="only.label">
          <mat-icon svgIcon="add" /></button>
      } @else if (actions().length) {
        <button mat-fab type="button" class="lo-fab" [matMenuTriggerFor]="menu" aria-label="Ajouter" title="Ajouter"><mat-icon svgIcon="add" /></button>
        <mat-menu #menu="matMenu" xPosition="before" yPosition="above">
          @for (action of actions(); track action.label) {
            <button mat-menu-item type="button" [disabled]="action.disabled ?? false" (click)="action.run()"><mat-icon [svgIcon]="action.icon" />{{ action.label }}</button>
          }
        </mat-menu>
      }
    }
  `,
})
export class AddButtonComponent {
  readonly actions = input.required<AddAction[]>()
  readonly handset = toSignal(inject(BreakpointObserver).observe(HANDSET_QUERY).pipe(map(state => state.matches)),
    { initialValue: globalThis.matchMedia?.(HANDSET_QUERY).matches ?? false })
}
