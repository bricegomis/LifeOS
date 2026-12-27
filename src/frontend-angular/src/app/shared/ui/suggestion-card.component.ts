import { Component, input, output } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { RouterLink } from '@angular/router'

/**
 * One of Claude's suggestions in the « Suggérés » tab of a library (ADR 0041): the item's picture (projected), name and facts, the
 * reason, then « Accepter », « Déjà vu » where the library offers it, and the refusal. Extra tags are projected with `card-tag`.
 */
@Component({
  selector: 'app-suggestion-card',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink],
  template: `
    <article class="card" [style.--cover]="coverWidth() + 'px'" [style.--phone-cover]="phoneCoverWidth() + 'px'">
      <a class="cover" [routerLink]="link()" [attr.aria-label]="'Ouvrir ' + name()"><ng-content /></a>
      <div class="body">
        <div class="head">
          <a class="name" [routerLink]="link()">{{ name() }}</a>
          <span class="lo-muted meta">{{ meta() }}</span>
          <ng-content select="[card-tag]" />
        </div>
        @if (reason()) { <p class="reason"><mat-icon svgIcon="smart_toy" /><span>{{ reason() }}</span></p> }
      </div>
      <div class="actions">
        <button mat-flat-button type="button" [disabled]="busy()" (click)="accept.emit()"><mat-icon svgIcon="bookmark_add" />Accepter</button>
        @if (seenLabel()) {
          <button mat-stroked-button type="button" [disabled]="busy()" (click)="seen.emit()"><mat-icon svgIcon="check" />{{ seenLabel() }}</button>
        }
        <button mat-stroked-button type="button" [disabled]="busy()" (click)="refuse.emit()"><mat-icon svgIcon="do_not_disturb_on" />{{ refuseLabel() }}</button>
      </div>
    </article>
  `,
  styles: [`
    :host { display: grid; min-width: 0; }
    .card {
      display: grid; grid-template-columns: var(--cover) minmax(0, 1fr); grid-template-rows: auto 1fr; gap: 8px 14px; padding: 14px; border-radius: 16px;
      background: var(--mat-sys-surface-container);
    }
    .cover { grid-row: 1 / span 2; align-self: start; border-radius: 8px; }
    .cover:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .body { display: flex; min-width: 0; flex-direction: column; gap: 8px; }
    .head { display: flex; flex-direction: column; }
    .name { color: var(--mat-sys-on-surface); font: var(--mat-sys-title-medium); text-decoration: none; }
    .name:hover { text-decoration: underline; }
    .meta { font: var(--mat-sys-body-small); }
    .reason { display: flex; gap: 8px; margin: 0; font: var(--mat-sys-body-medium); }
    .reason mat-icon { flex: 0 0 auto; width: 20px; height: 20px; color: var(--mat-sys-primary); }
    .actions { display: flex; flex-wrap: wrap; align-self: end; gap: 8px; }
    .actions button { white-space: nowrap; }
    @media (max-width: 760px) {
      .card { grid-template-columns: var(--phone-cover) minmax(0, 1fr); grid-template-rows: auto auto; }
      .cover { grid-row: 1; }
      .actions { grid-column: 1 / -1; }
      .actions button { flex: 1 0 auto; }
    }
  `],
})
export class SuggestionCardComponent {
  /** The item's sheet. */
  readonly link = input.required<string[]>()
  readonly name = input.required<string>()
  readonly meta = input('')
  readonly reason = input<string | null>(null)
  readonly refuseLabel = input('Pas envie')
  /** Empty = no « already done » button. */
  readonly seenLabel = input('')
  readonly busy = input(false)
  readonly coverWidth = input(88)
  readonly phoneCoverWidth = input(72)
  readonly accept = output()
  readonly refuse = output()
  readonly seen = output()
}
