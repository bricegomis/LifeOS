import { BreakpointObserver } from '@angular/cdk/layout'
import { Component, inject, input, output, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { Router, RouterLink } from '@angular/router'
import { HANDSET_QUERY } from './breakpoints'

/** Distance of a swipe that ticks the row, in px. */
export const SWIPE_THRESHOLD = 80

/** Colour family of the dot that tells a row's module at a glance. */
export type CheckRowTone = 'tasks' | 'home' | 'sport' | 'health' | 'food'

/**
 * The one row for what gets ticked (ADR 0023): the check on the left, a dot of the module's colour (or
 * the item's photo, projected with `rowLead` and `hasLead`), title and details that open the item, then an optional
 * action on the right (`rowAction`: « Démarrer », « +20 », « Sauter »). On the phone, swiping a checkable row to the
 * right ticks it (or unticks a done one). Put rows in a `lo-list`.
 */
@Component({
  selector: 'app-check-row',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink],
  host: {
    class: 'lo-row lo-check-row', '[class.is-done]': 'done()', '[class.is-swiping]': 'swipe() > 0',
    '[style.--swipe.px]': 'swipe()', '[attr.data-swipe-label]': 'done() ? "À refaire" : "Fait"',
    '(pointerdown)': 'swipeStart($event)', '(pointermove)': 'swipeMove($event)',
    '(pointerup)': 'swipeEnd()', '(pointercancel)': 'swipeCancel()',
  },
  template: `
    @if (checkable()) {
      <button mat-icon-button type="button" class="check" [class.is-on]="done()" [disabled]="busy()"
        [attr.aria-label]="done() ? uncheckLabel() || 'Décocher « ' + title() + ' »' : checkLabel() || 'Marquer « ' + title() + ' » comme fait'"
        [attr.title]="done() ? 'Décocher' : 'Marquer comme fait'" (click)="check.emit()">
        <mat-icon [svgIcon]="done() ? 'check_circle' : 'radio_button_unchecked'" />
      </button>
    } @else {
      <span class="check-space" [class.is-flush]="!indent()" aria-hidden="true"></span>
    }
    <a class="main" [routerLink]="link()" (click)="open($event)">
      <span class="lead">@if (!hasLead()) { <span class="dot" [attr.data-tone]="tone()"></span> }<ng-content select="[rowLead]" /></span>
      <span class="text">
        <span class="title">{{ title() }}</span>
        @if (sub()) { <span class="sub" [class.is-late]="late()">{{ sub() }}</span> }
        @if (percent() !== null) { <span class="bar" aria-hidden="true"><span [style.width.%]="percent()"></span></span> }
        <ng-content select="[rowTags]" />
      </span>
    </a>
    <ng-content select="[rowAction]" />
  `,
  styles: [`
    :host { position: relative; min-height: 56px; gap: 0; padding-right: 8px; overflow: hidden; touch-action: pan-y; }
    /* Swipe right to tick (ADR 0023): the row slides over a band that says what will happen. */
    :host > * { transform: translateX(var(--swipe, 0px)); }
    :host(.is-swiping) { background: var(--mat-sys-primary); }
    :host(.is-swiping) > * { background: var(--mat-sys-surface); }
    :host(.is-swiping)::before {
      content: attr(data-swipe-label); position: absolute; top: 50%; left: 16px; transform: translateY(-50%);
      color: var(--mat-sys-on-primary); font: var(--mat-sys-label-large);
    }
    @media (prefers-reduced-motion: no-preference) { :host(:not(.is-swiping)) > * { transition: transform 150ms ease; } }
    .check { flex: 0 0 auto; margin-left: 4px; color: var(--mat-sys-on-surface-variant); }
    .check.is-on { color: var(--mat-sys-primary); }
    .check-space { flex: 0 0 44px; }
    .check-space.is-flush { flex-basis: 12px; }
    .main { display: flex; min-width: 0; flex: 1 1 auto; align-items: center; gap: 12px; padding: 8px 8px 8px 4px; color: inherit; text-decoration: none; }
    .main:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; border-radius: 8px; }
    .lead { display: flex; flex: 0 0 auto; align-items: center; justify-content: center; min-width: 10px; }
    .lead ::ng-deep .lo-media { width: 36px !important; height: 36px !important; overflow: hidden; border-radius: 8px; }
    .dot { width: 10px; height: 10px; border-radius: 5px; background: var(--mat-sys-primary); }
    .dot[data-tone='tasks'] { background: var(--mat-sys-primary); }
    .dot[data-tone='home'] { background: var(--mat-sys-tertiary); }
    .dot[data-tone='sport'] { background: var(--mat-sys-secondary); }
    .dot[data-tone='health'] { background: color-mix(in srgb, var(--mat-sys-error) 55%, var(--mat-sys-tertiary)); }
    .dot[data-tone='food'] { background: var(--mat-sys-outline); }
    .text { display: flex; min-width: 0; flex: 1 1 auto; flex-direction: column; gap: 2px; }
    .title { overflow: hidden; font: var(--mat-sys-body-large); text-overflow: ellipsis; }
    .sub { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-medium); }
    .sub.is-late { color: var(--mat-sys-error); }
    .bar { display: block; height: 4px; margin-top: 4px; overflow: hidden; border-radius: 2px; background: var(--mat-sys-secondary-container); }
    .bar span { display: block; height: 100%; background: var(--mat-sys-primary); }
    :host(.is-done) .title { color: var(--mat-sys-on-surface-variant); text-decoration: line-through; }
    :host ::ng-deep [rowAction] { flex: 0 0 auto; }
  `],
})
export class CheckRowComponent {
  readonly title = input.required<string>()
  readonly sub = input('')
  /** The details in the error colour: late, overdue. */
  readonly late = input(false)
  readonly done = input(false)
  /** Without a check (a sport routine is started, a challenge gets a set), the row keeps its alignment. */
  readonly checkable = input(true)
  /** Without a check, keep the check's room so the row lines up with checkable ones; false in a list without checks. */
  readonly indent = input(true)
  readonly checkLabel = input('')
  readonly uncheckLabel = input('')
  readonly busy = input(false)
  readonly link = input.required<string | unknown[]>()
  readonly tone = input<CheckRowTone>('tasks')
  /** A photo is projected with `rowLead` in place of the dot. */
  readonly hasLead = input(false)
  /** A progress bar under the details (a challenge, a goal), 0 to 100. */
  readonly percent = input<number | null>(null)
  /** On the computer, opens the item in the side panel instead (`todo/<id>`, ADR 0023); its page stays a ctrl-click away. */
  readonly panel = input<string | null>(null)
  readonly check = output<void>()
  private readonly router = inject(Router)
  private readonly breakpoints = inject(BreakpointObserver)

  /** How far the row is pulled to the right by a finger (touch only), in px. */
  readonly swipe = signal(0)
  private start: { x: number, y: number, id: number } | null = null
  private swiped = false

  swipeStart(event: PointerEvent): void {
    if (event.pointerType !== 'touch' || !this.checkable() || this.busy()) return
    this.start = { x: event.clientX, y: event.clientY, id: event.pointerId }
  }

  swipeMove(event: PointerEvent): void {
    if (!this.start || event.pointerId !== this.start.id) return
    const dx = event.clientX - this.start.x, dy = Math.abs(event.clientY - this.start.y)
    // A vertical move is the page scrolling: give up the swipe.
    if (this.swipe() === 0 && dy > 10 && dy > dx) { this.start = null; return }
    if (dx > 8) this.swipe.set(Math.min(dx, 160))
  }

  swipeEnd(): void {
    const done = this.swipe() >= SWIPE_THRESHOLD
    this.swiped = this.swipe() > 8
    this.start = null
    this.swipe.set(0)
    if (done) this.check.emit()
  }

  swipeCancel(): void { this.start = null; this.swipe.set(0) }

  open(event: MouseEvent): void {
    // The click that ends a swipe does not open the item.
    if (this.swiped) { this.swiped = false; event.preventDefault(); return }
    const panel = this.panel()
    if (!panel || this.breakpoints.isMatched(HANDSET_QUERY) || event.ctrlKey || event.metaKey || event.shiftKey || event.button !== 0) return
    event.preventDefault()
    void this.router.navigate([{ outlets: { panel: panel.split('/') } }])
  }
}
