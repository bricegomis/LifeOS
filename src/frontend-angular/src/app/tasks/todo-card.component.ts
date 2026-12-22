import { Component, computed, input, output } from '@angular/core'
import { CheckRowComponent } from '@/app/shared/ui/check-row.component'
import { TaskImageComponent } from './task-image.component'
import { todoMeta } from './task-format'
import type { TodoDto } from './tasks.models'

/**
 * A todo as a row (ADR 0017, ADR 0023): the check, its photo when it has one (the module's dot otherwise),
 * title, details, priority and tags.
 */
@Component({
  selector: 'app-todo-card',
  standalone: true,
  imports: [CheckRowComponent, TaskImageComponent],
  host: { class: 'lo-row-host' },
  template: `
    @let t = todo();
    <app-check-row [hasLead]="t.hasImage" [title]="t.title" [sub]="meta()" [late]="t.isLate && showDue()" [done]="t.state !== 'open'" [checkable]="t.state !== 'abandoned'"
      [busy]="busy()" [link]="['/tasks/todo', t.id]" [panel]="'todo/' + t.id" tone="tasks" [uncheckLabel]="'Rouvrir « ' + t.title + ' »'" [holdable]="t.state === 'open'" holdLabel="Reporter" (hold)="postpone.emit(t)" (check)="tick.emit(t)">
      @if (t.hasImage) { <app-task-image rowLead [todoId]="t.id" [hasImage]="true" [title]="t.title" [version]="t.updatedAt" [size]="36" /> }
      @if (t.priority !== 'normal' || t.tags.length) {
        <span rowTags class="lo-tags">
          @if (t.priority === 'high') { <span class="lo-tag is-off">Priorité haute</span> }
          @if (t.priority === 'low') { <span class="lo-tag">Priorité basse</span> }
          @for (tag of t.tags; track tag) { <span class="lo-tag tag">{{ tag }}</span> }
        </span>
      }
    </app-check-row>
  `,
  styles: [`
    .lo-tags { margin-top: 2px; }
    .tag { background: transparent; border: 1px solid var(--mat-sys-outline-variant); }
  `],
})
export class TodoCardComponent {
  readonly todo = input.required<TodoDto>()
  readonly today = input.required<string>()
  readonly showDue = input(false)
  /** Hidden on the project's own page. */
  readonly showProject = input(true)
  readonly busy = input(false)
  readonly tick = output<TodoDto>()
  /** « Reporter »: the row's button, or a long press on the phone (ADR 0023). */
  readonly postpone = output<TodoDto>()
  readonly meta = computed(() => todoMeta(this.todo(), this.today(), this.showDue(), this.showProject()))
}
