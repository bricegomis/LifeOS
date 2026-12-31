import { Component, computed, input, output } from '@angular/core'
import { MatIconModule } from '@angular/material/icon'
import { clock, minutesOf } from './planner-rules'
import type { PlannedTaskDto } from './planning.models'
import { canTick, taskMeta, taskRange } from './task-rules'

/** What a task with a time shows in its block of the Semainier (ADR 0050): its tick, its time, its title, « Privé » and what it overlaps. */
@Component({
  selector: 'app-task-block',
  standalone: true,
  imports: [MatIconModule],
  host: { '[class.is-narrow]': 'narrow()', '[class.is-short]': 'short()', '[class.is-phone]': 'phone()', '[class.is-done]': 'task().state === "done"', '[class.is-late]': 'task().state === "late"' },
  template: `
    <button type="button" class="tick" [disabled]="!canTick()" (pointerdown)="$event.stopPropagation()" (keydown)="$event.stopPropagation()"
      (click)="$event.stopPropagation(); tick.emit()" [attr.aria-label]="(task().state === 'done' ? 'Décocher « ' : 'Cocher « ') + task().title + ' »'">
      <mat-icon [svgIcon]="task().state === 'done' ? 'check_circle' : 'radio_button_unchecked'" /></button>
    <span class="time">{{ time() }}</span>
    @if (warns()) { <mat-icon svgIcon="warning" class="warn" /> }
    @if (task().private) { <mat-icon svgIcon="lock" /> }
    <span class="title">{{ task().title }}</span>
    @if (meta()) { <span class="meta">{{ meta() }}</span> }
  `,
  styles: [`
    /* First line: tick, time and marks; then the title over the whole width, beside a session a column is narrow. */
    :host { display: flex; flex-wrap: wrap; align-items: center; align-content: flex-start; gap: 1px 4px; min-width: 0; height: 100%; }
    mat-icon { flex: none; width: 14px; height: 14px; }
    .tick {
      display: inline-flex; flex: none; margin: -2px 0 -2px -3px; padding: 2px; border: 0; border-radius: 999px; background: transparent; color: var(--mat-sys-primary); cursor: pointer;
    }
    .tick:disabled { color: var(--mat-sys-outline-variant); cursor: default; }
    .tick:focus-visible { outline: 2px solid var(--mat-sys-primary); }
    .tick mat-icon { width: 18px; height: 18px; }
    .time, .meta { overflow: hidden; font: var(--mat-sys-label-small); color: var(--mat-sys-on-surface-variant); white-space: nowrap; text-overflow: ellipsis; }
    .time { flex: 1 1 0; }
    .title { display: -webkit-box; flex: 0 0 100%; overflow: hidden; font: var(--mat-sys-label-large); overflow-wrap: anywhere; -webkit-line-clamp: 2; -webkit-box-orient: vertical; }
    .meta { flex: 0 0 100%; }
    .warn { color: var(--mat-sys-error); }
    :host(.is-late) .meta, :host(.is-late) .time { color: var(--mat-sys-error); }
    :host(.is-done) .title { text-decoration: line-through; }
    :host(.is-narrow) { column-gap: 2px; }
    :host(.is-narrow) .title { font: var(--mat-sys-label-medium); }
    :host(.is-narrow) .tick mat-icon { width: 16px; height: 16px; }
    :host(.is-narrow) .tick { margin-left: -5px; }
    :host(.is-narrow) .time { overflow: visible; }
    :host(.is-narrow:not(.is-short)) .warn, :host(.is-narrow:not(.is-short)) > mat-icon { order: 1; }
    :host(.is-short) { flex-wrap: nowrap; align-content: center; }
    :host(.is-short) .time { flex: none; }
    :host(.is-short) .title { display: block; flex: 1 1 0; min-width: 0; white-space: nowrap; text-overflow: ellipsis; }
    :host(.is-short) .meta { display: none; }
    :host(.is-short) .warn, :host(.is-short) mat-icon[svgIcon='lock'] { order: 1; }
    :host(.is-phone) .time, :host(.is-phone) .meta { font: var(--mat-sys-label-medium); }
    :host(.is-phone) .title { font: var(--mat-sys-title-small); }
    :host(.is-phone) .tick { margin: -8px 0 -8px -8px; padding: 8px; }
    :host(.is-phone) .tick mat-icon { width: 22px; height: 22px; }
  `],
})
export class TaskBlockComponent {
  readonly task = input.required<PlannedTaskDto>()
  /** Room for one line only. */
  readonly short = input(false)
  /** Beside another block on the computer. */
  readonly narrow = input(false)
  readonly phone = input(false)
  readonly warns = input(false)
  /** Its start while it is dragged, in minutes. */
  readonly draggedTo = input<number | null>(null)
  readonly tick = output<void>()
  readonly canTick = computed(() => canTick(this.task()))
  readonly meta = computed(() => taskMeta(this.task()))
  readonly time = computed(() => {
    const at = this.draggedTo()
    return at !== null ? clock(at) : this.short() || this.narrow() ? clock(minutesOf(this.task().at!)) : taskRange(this.task())
  })
}
