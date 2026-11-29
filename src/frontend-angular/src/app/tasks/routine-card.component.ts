import { Component, computed, input, output } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { CheckRowComponent } from '@/app/shared/ui/check-row.component'
import { routineMeta } from './routine-rules'
import { TaskImageComponent } from './task-image.component'
import type { TaskRoutineDto } from './tasks.models'

/**
 * A household routine as a row (ADR 0017, ADR 0023): the check closes the open due day, « Sauter » on the
 * right skips it; details give the due day, recurrence, streak, priority and tags.
 */
@Component({
  selector: 'app-routine-card',
  standalone: true,
  imports: [CheckRowComponent, MatButtonModule, MatIconModule, TaskImageComponent],
  host: { class: 'lo-row-host' },
  template: `
    @let r = routine();
    <app-check-row [hasLead]="r.hasImage" [title]="r.title" [sub]="struck() ? 'Fait aujourd’hui' : meta()" [late]="r.isLate && !struck()" [done]="struck()"
      [checkable]="canAct() || struck()" [busy]="busy() || struck()" [link]="['/tasks/routine', r.id]" [panel]="'routine/' + r.id" tone="home"
      [checkLabel]="'Marquer « ' + r.title + ' » comme fait aujourd’hui'" [holdable]="canAct()" (hold)="skip.emit(r)" (check)="done.emit(r)">
      @if (r.hasImage) { <app-task-image rowLead kind="routines" [todoId]="r.id" [hasImage]="true" [title]="r.title" [version]="r.updatedAt" [size]="36" /> }
      @if ((r.streak > 0 && r.state !== 'stopped') || r.priority !== 'normal' || r.tags.length) {
        <span rowTags class="lo-tags">
          @if (r.streak > 0 && r.state !== 'stopped') { <span class="lo-tag is-ok">Série {{ r.streak }}</span> }
          @if (r.priority === 'high') { <span class="lo-tag is-off">Priorité haute</span> }
          @if (r.priority === 'low') { <span class="lo-tag">Priorité basse</span> }
          @for (tag of r.tags; track tag) { <span class="lo-tag tag">{{ tag }}</span> }
        </span>
      }
      @if (canAct()) {
        <button rowAction mat-icon-button type="button" [disabled]="busy()" [attr.aria-label]="'Sauter « ' + r.title + ' » cette fois'"
          title="Sauter cette fois" (click)="skip.emit(r)"><mat-icon svgIcon="redo" /></button>
      }
    </app-check-row>
  `,
  styles: [`
    .lo-tags { margin-top: 2px; }
    .tag { background: transparent; border: 1px solid var(--mat-sys-outline-variant); }
  `],
})
export class RoutineCardComponent {
  readonly routine = input.required<TaskRoutineDto>()
  readonly today = input.required<string>()
  readonly showDue = input(false)
  /** The "done today" copy of a routine on the today page: struck through, no action. */
  readonly doneCopy = input(false)
  readonly busy = input(false)
  readonly done = output<TaskRoutineDto>()
  readonly skip = output<TaskRoutineDto>()
  readonly struck = computed(() => this.doneCopy())
  readonly canAct = computed(() => !this.doneCopy() && this.routine().state === 'active' && !!this.routine().nextDueOn)
  readonly meta = computed(() => routineMeta(this.routine(), this.today(), this.showDue()))
}
