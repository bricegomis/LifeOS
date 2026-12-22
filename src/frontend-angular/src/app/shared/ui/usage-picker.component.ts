import { Component, input, output } from '@angular/core'
import { MatIconModule } from '@angular/material/icon'
import { MatSlideToggleModule } from '@angular/material/slide-toggle'
import { effectiveOff, toggled, USAGE_GROUPS, USAGES, type Usage } from '@/app/core/usages/usages'

/** One switch per usage, by group (ADR 0044): the first connection and Paramètres › Usages. */
@Component({
  selector: 'app-usage-picker',
  standalone: true,
  imports: [MatIconModule, MatSlideToggleModule],
  template: `
    @for (group of groups; track group.name) {
      <section class="group">
        <h2>{{ group.name }}</h2>
        <div class="grid">
          @for (usage of group.usages; track usage.id) {
            <div class="usage" [class.is-locked]="locked(usage)">
              <mat-icon [svgIcon]="usage.icon" aria-hidden="true" />
              <span class="text"><span class="label">{{ usage.label }}</span>
                <span class="sub">{{ locked(usage) ? 'Active l’Alimentation ou le Sport pour l’utiliser' : usage.description }}</span></span>
              <mat-slide-toggle [checked]="on(usage)" [disabled]="busy() || locked(usage) || isLast(usage)"
                [aria-label]="usage.label" (change)="toggle(usage)" />
            </div>
          }
        </div>
      </section>
    }
  `,
  styles: [`
    :host { display: flex; flex-direction: column; gap: 16px; }
    .group h2 { margin: 0 0 8px; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-label-large); }
    .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(100%, 300px), 1fr)); gap: 8px; }
    .usage {
      display: flex; min-height: 68px; align-items: center; gap: 12px; padding: 10px 14px; border: 1px solid var(--mat-sys-outline-variant);
      border-radius: 12px; background: var(--mat-sys-surface);
    }
    .usage.is-locked { opacity: .6; }
    .usage > mat-icon { flex: 0 0 auto; color: var(--mat-sys-primary); }
    .text { display: flex; min-width: 0; flex: 1 1 auto; flex-direction: column; }
    .label { font: var(--mat-sys-title-small); }
    .sub { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
  `],
})
export class UsagePickerComponent {
  /** The usages switched off. */
  readonly disabled = input.required<readonly string[]>()
  readonly busy = input(false)
  readonly changed = output<string[]>()
  readonly groups = USAGE_GROUPS.map(name => ({ name, usages: USAGES.filter(usage => usage.group === name) }))

  on(usage: Usage): boolean { return !effectiveOff(this.disabled()).has(usage.id) }
  locked(usage: Usage): boolean { return usage.id === 'planning' && this.disabled().includes('food') && this.disabled().includes('sport') }
  /** The last usage on cannot be switched off. */
  isLast(usage: Usage): boolean { return this.on(usage) && toggled(this.disabled(), usage.id) === null }

  toggle(usage: Usage): void {
    const next = toggled(this.disabled(), usage.id)
    if (next) this.changed.emit(next)
  }
}
