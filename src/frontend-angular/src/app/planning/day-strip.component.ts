import { Component, computed, input, model, output } from '@angular/core'
import { MatIconModule } from '@angular/material/icon'
import type { CalendarDay } from './planner-rules'
import type { PlannedTaskDto } from './planning.models'
import { canTick, isLateTask, isMovable, taskKey, taskMeta } from './task-rules'
import type { WeekGestures } from './week-gestures'

/** Tasks shown per day before « + N autres ». */
const STRIP_LINES = 3

/**
 * « Dans la journée » (ADR 0050): the tasks of a day without a time, at the top of its column, ticked in place. A todo is pulled
 * from here onto an hour; a routine stays, its time is changed on its own page. On the phone the strip stays in view above the hours.
 */
@Component({
  selector: 'app-day-strip',
  standalone: true,
  imports: [MatIconModule],
  host: { role: 'group', '[attr.data-day]': 'day().date', '[attr.aria-label]': '"Dans la journée, " + day().label', '[class.is-phone]': 'phone()', '[class.is-target]': 'target()', '[class.is-unfolded]': 'unfolded()' },
  template: `
    @if (phone()) { <span class="heading">Dans la journée</span> }
    @for (t of shown(); track taskKey(t)) {
      <div class="row" [class.is-late]="isLate(t)" [class.is-done]="t.state === 'done'" [class.is-fixed]="!isMovable(t)" [class.is-dragging]="gestures().stripDrag()?.key === taskKey(t)"
        (pointerdown)="gestures().startStrip($event, t)" (contextmenu)="$event.preventDefault()">
        <button type="button" class="tick" [disabled]="!canTick(t)" (pointerdown)="$event.stopPropagation()" (click)="tick.emit(t)"
          [attr.aria-label]="(t.state === 'done' ? 'Décocher « ' : 'Cocher « ') + t.title + ' »'"><mat-icon [svgIcon]="t.state === 'done' ? 'check_circle' : 'radio_button_unchecked'" /></button>
        <button type="button" class="open" (click)="openTask.emit(t)" [attr.title]="t.title"><span class="title">{{ t.title }}</span>@if (taskMeta(t)) { <span class="meta">{{ taskMeta(t) }}</span> }</button>
      </div>
    }
    @if (left()) { <button type="button" class="more" (click)="unfolded.set(true)">+ {{ left() }} autres</button> }
    @else if (foldable()) { <button type="button" class="more" (click)="unfolded.set(false)">Réduire</button> }
  `,
  styles: [`
    :host {
      display: flex; flex-direction: column; gap: 2px; min-width: 0; padding: 4px 3px; box-sizing: border-box;
      border-left: 1px solid var(--mat-sys-outline-variant); border-bottom: 1px solid var(--mat-sys-outline-variant);
    }
    :host(.is-target) { background: color-mix(in srgb, var(--mat-sys-primary) 12%, transparent); }
    .row {
      display: flex; align-items: center; min-width: 0; padding: 0 4px 0 2px; border: 1px solid var(--mat-sys-outline-variant); border-radius: 8px; cursor: grab; touch-action: pan-y;
      background: var(--mat-sys-surface-container-lowest); color: var(--mat-sys-on-surface); -webkit-touch-callout: none;
    }
    .row.is-fixed { cursor: pointer; }
    .row.is-late { border-color: var(--mat-sys-error); }
    .row.is-late .meta { color: var(--mat-sys-error); }
    .row.is-done { background: var(--mat-sys-surface-container-high); color: var(--mat-sys-on-surface-variant); }
    .row.is-done .title { text-decoration: line-through; }
    .row.is-dragging { opacity: .5; touch-action: none; }
    button { border: 0; background: transparent; cursor: inherit; }
    button:focus-visible { outline: 2px solid var(--mat-sys-primary); }
    .tick { display: inline-flex; flex: none; padding: 2px; border-radius: 999px; color: var(--mat-sys-primary); cursor: pointer; }
    .tick:disabled { color: var(--mat-sys-outline-variant); cursor: default; }
    .tick mat-icon { width: 18px; height: 18px; }
    .open { display: flex; flex: 1 1 auto; flex-direction: column; min-width: 0; padding: 3px 2px; color: inherit; text-align: left; }
    .title, .meta { overflow: hidden; white-space: nowrap; text-overflow: ellipsis; }
    .title { font: var(--mat-sys-label-medium); }
    .meta { font: var(--mat-sys-label-small); color: var(--mat-sys-on-surface-variant); }
    .more { padding: 2px 4px; color: var(--mat-sys-primary); font: var(--mat-sys-label-small); cursor: pointer; }
    :host(.is-phone) { position: sticky; top: 0; z-index: 4; grid-column: 1 / -1; gap: 4px; padding: 8px; border-left: 0; background: var(--mat-sys-surface); }
    /* Unfolded it may be taller than the screen: it then scrolls with the page. */
    :host(.is-phone.is-unfolded) { position: relative; }
    :host(.is-phone.is-target) { background: var(--mat-sys-surface-container-high); }
    :host(.is-phone) .heading { font: var(--mat-sys-label-medium); color: var(--mat-sys-on-surface-variant); }
    :host(.is-phone) .open { flex-direction: row; align-items: baseline; gap: 8px; padding: 9px 4px; }
    :host(.is-phone) .title { font: var(--mat-sys-label-large); }
    :host(.is-phone) .meta { flex: none; }
    :host(.is-phone) .tick { padding: 7px; }
    :host(.is-phone) .tick mat-icon { width: 22px; height: 22px; }
    :host(.is-phone) .more { padding: 6px; font: var(--mat-sys-label-large); }
  `],
})
export class DayStripComponent {
  readonly day = input.required<CalendarDay>()
  readonly tasks = input.required<PlannedTaskDto[]>()
  readonly gestures = input.required<WeekGestures>()
  readonly phone = input(false)
  /** Every task of every day shown; shared by the days, whose strips have one height. */
  readonly unfolded = model(false)
  readonly tick = output<PlannedTaskDto>()
  readonly openTask = output<PlannedTaskDto>()

  readonly foldable = computed(() => this.tasks().length > STRIP_LINES + 1)
  readonly shown = computed(() => this.foldable() && !this.unfolded() ? this.tasks().slice(0, STRIP_LINES) : this.tasks())
  readonly left = computed(() => this.tasks().length - this.shown().length)
  /** A task pulled over this strip would come to this day. */
  readonly target = computed(() => {
    const target = this.gestures().stripDrag()?.target
    return target?.at === null && target.date === this.day().date
  })
  readonly taskKey = taskKey
  readonly taskMeta = taskMeta
  readonly isLate = isLateTask
  readonly isMovable = isMovable
  readonly canTick = canTick
}
