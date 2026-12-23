import { BreakpointObserver } from '@angular/cdk/layout'
import { Component, DestroyRef, ElementRef, inject, input, output, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { Router, RouterLink } from '@angular/router'
import { HANDSET_QUERY } from './breakpoints'
import { HOLD_MS, swipeStep, swipeTicks, type SwipeMode } from './swipe'

/** Colour family of the dot that tells a row's module at a glance. */
export type CheckRowTone = 'tasks' | 'home' | 'sport' | 'health'

/**
 * The one row for what gets ticked (ADR 0023): the check on the left, a dot of the module's colour (or
 * the item's photo, projected with `rowLead` and `hasLead`), title and details that open the item, then an optional
 * action on the right (`rowAction`: « Démarrer », « +20 », « Sauter »). On the phone, swiping a checkable row to the
 * left ticks it (or unticks a done one). What a long press does always has a button too (`holdLabel`, or the row's own action). Put rows in a `lo-list`.
 */
@Component({
  selector: 'app-check-row',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink],
  host: {
    class: 'lo-row lo-check-row', '[class.is-done]': 'done()', '[class.is-swiping]': 'swipe() > 0',
    '[style.--swipe.px]': 'swipe()', '[attr.data-swipe-label]': 'done() ? "À refaire" : "Fait"',
    '(keydown)': 'key($event)',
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
      @if (tone() || hasLead()) { <span class="lead">@if (!hasLead()) { <span class="dot" [attr.data-tone]="tone()"></span> }<ng-content select="[rowLead]" /></span> }
      <span class="text">
        <span class="title">{{ title() }}</span>
        @if (sub()) { <span class="sub" [class.is-late]="late()">{{ sub() }}</span> }
        @if (percent() !== null) { <span class="bar" aria-hidden="true"><span [style.width.%]="percent()"></span></span> }
        <ng-content select="[rowTags]" />
      </span>
    </a>
    <ng-content select="[rowAction]" />
    @if (holdable() && holdLabel()) {
      <button mat-icon-button type="button" class="hold" [disabled]="busy()" [attr.aria-label]="holdLabel() + ' « ' + title() + ' »'" [attr.title]="holdLabel()" (click)="hold.emit()">
        <mat-icon [svgIcon]="holdIcon()" /></button>
    }
  `,
  styles: [`
    :host { position: relative; min-height: 56px; gap: 0; padding-right: 8px; overflow: hidden; touch-action: pan-y; -webkit-user-select: none; user-select: none; -webkit-touch-callout: none; }
    /* Swipe left to tick (ADR 0023): the row slides over a band that says what will happen. */
    :host > * { transform: translateX(calc(-1 * var(--swipe, 0px))); }
    :host(.is-swiping) { background: var(--mat-sys-primary); }
    :host(.is-swiping) > * { background: var(--lo-row-surface, var(--mat-sys-surface)); }
    :host(.is-swiping)::before {
      content: attr(data-swipe-label); position: absolute; top: 50%; right: 16px; transform: translateY(-50%);
      color: var(--mat-sys-on-primary); font: var(--mat-sys-label-large);
    }
    @media (prefers-reduced-motion: no-preference) { :host(:not(.is-swiping)) > * { transition: transform 150ms ease; } }
    .check { flex: 0 0 auto; margin-left: 4px; color: var(--mat-sys-on-surface-variant); }
    .check.is-on { color: var(--mat-sys-primary); }
    .hold { flex: 0 0 auto; color: var(--mat-sys-on-surface-variant); }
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
    .text { display: flex; min-width: 0; flex: 1 1 auto; flex-direction: column; gap: 2px; }
    .title { overflow: hidden; font: var(--mat-sys-body-large); text-overflow: ellipsis; }
    .sub { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-medium); }
    .sub.is-late { color: var(--lo-row-late, var(--mat-sys-error)); }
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
  /** Null: no dot, when the list around says what the row is. */
  readonly tone = input<CheckRowTone | null>('tasks')
  /** A photo is projected with `rowLead` in place of the dot. */
  readonly hasLead = input(false)
  /** A progress bar under the details (a challenge, a goal), 0 to 100. */
  readonly percent = input<number | null>(null)
  /** On the computer, opens the item in the side panel instead (`todo/<id>`, ADR 0023); its page stays a ctrl-click away. */
  readonly panel = input<string | null>(null)
  /** Whether a long press means something here (the parent listens to `hold`). */
  readonly holdable = input(false)
  /** Names what the long press does (« Reporter ») and shows it as a button at the end of the row: a gesture alone is not found. */
  readonly holdLabel = input('')
  readonly holdIcon = input('event_repeat')
  readonly check = output<void>()
  /** A long press on the phone, or the button named by `holdLabel` (ADR 0023): postpone a todo, skip a routine. */
  readonly hold = output<void>()
  private readonly router = inject(Router)
  private readonly breakpoints = inject(BreakpointObserver)

  /** How far the row is pulled to the left by a finger, in px. */
  readonly swipe = signal(0)
  private gesture: { x: number, y: number, mode: SwipeMode } | null = null
  private swiped = false

  /**
   * Touch events rather than pointer events: Safari on the iPhone cancels pointer events on a link as soon as it
   * thinks the finger drags it. The move listener is not passive, so a horizontal swipe can stop Safari's own handling.
   */
  constructor() {
    const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement
    let holdTimer: ReturnType<typeof setTimeout> | undefined
    let holdFrom = { x: 0, y: 0 }
    const stopHold = () => { clearTimeout(holdTimer); holdTimer = undefined }
    const start = (event: TouchEvent) => {
      const touch = event.touches[0]
      this.gesture = event.touches.length === 1 && touch && this.checkable() && !this.busy() ? { x: touch.clientX, y: touch.clientY, mode: 'pending' } : null
      stopHold()
      if (event.touches.length === 1 && touch && this.holdable()) {
        holdFrom = { x: touch.clientX, y: touch.clientY }
        holdTimer = setTimeout(() => {
          holdTimer = undefined
          this.gesture = null
          this.swipe.set(0)
          this.swiped = true // the click that follows the press does not open the item
          this.hold.emit()
        }, HOLD_MS)
      }
    }
    const move = (event: TouchEvent) => {
      const touch = event.touches[0]
      // Any real move is a scroll or a swipe, not a long press.
      if (touch && holdTimer && Math.hypot(touch.clientX - holdFrom.x, touch.clientY - holdFrom.y) > 8) stopHold()
      if (!this.gesture || !touch) return
      const step = swipeStep(this.gesture.mode, touch.clientX - this.gesture.x, touch.clientY - this.gesture.y)
      this.gesture.mode = step.mode
      if (step.mode === 'scroll') { this.gesture = null; this.swipe.set(0); return }
      if (step.mode === 'swipe') { if (event.cancelable) event.preventDefault(); this.swipe.set(step.offset) }
    }
    const end = () => {
      stopHold()
      const ticks = this.gesture !== null && swipeTicks(this.gesture.mode, this.swipe())
      this.swiped = this.gesture?.mode === 'swipe'
      this.gesture = null
      this.swipe.set(0)
      if (ticks) this.check.emit()
    }
    const cancel = () => { stopHold(); this.gesture = null; this.swipe.set(0) }
    host.addEventListener('touchstart', start, { passive: true })
    host.addEventListener('touchmove', move, { passive: false })
    host.addEventListener('touchend', end)
    host.addEventListener('touchcancel', cancel)
    inject(DestroyRef).onDestroy(() => {
      stopHold()
      host.removeEventListener('touchstart', start)
      host.removeEventListener('touchmove', move)
      host.removeEventListener('touchend', end)
      host.removeEventListener('touchcancel', cancel)
    })
  }

  /** Keyboard (ADR 0023): ↑ ↓ move between the rows of the page, Espace ticks the focused row. */
  key(event: KeyboardEvent): void {
    const target = event.target as HTMLElement | null
    if (!target?.classList.contains('main')) return
    if (event.key === ' ' && this.checkable() && !this.busy()) {
      event.preventDefault()
      this.check.emit()
    } else if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      const rows = Array.from(document.querySelectorAll<HTMLElement>('app-check-row a.main'))
      const next = rows[rows.indexOf(target) + (event.key === 'ArrowDown' ? 1 : -1)]
      if (next) { event.preventDefault(); next.focus() }
    }
  }

  open(event: MouseEvent): void {
    // The click that ends a swipe does not open the item.
    if (this.swiped) { this.swiped = false; event.preventDefault(); return }
    const panel = this.panel()
    if (!panel || this.breakpoints.isMatched(HANDSET_QUERY) || event.ctrlKey || event.metaKey || event.shiftKey || event.button !== 0) return
    event.preventDefault()
    void this.router.navigate([{ outlets: { panel: panel.split('/') } }])
  }
}
