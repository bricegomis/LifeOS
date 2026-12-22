import { Component, input, output } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'

/** The rating of a public source on the sheet of a library item (ADR 0041), linked to its page there, with the button that asks again or fixes a wrong match. */
@Component({
  selector: 'app-source-pill',
  standalone: true,
  imports: [MatButtonModule, MatIconModule],
  template: `
    @if (url(); as href) {
      <a class="pill" [href]="href" target="_blank" rel="noopener" [attr.aria-label]="site() + ' : ' + value() + ' sur ' + scale() + ', ' + detail() + ' (ouvre le site)'">
        <span class="value">{{ value() }}</span>
        <span class="text"><span class="site">{{ site() }}</span><span class="detail">{{ detail() }}</span></span>
        <mat-icon svgIcon="open_in_new" aria-hidden="true" />
      </a>
    } @else {
      <span class="pill">
        <span class="value">{{ value() }}</span>
        <span class="text"><span class="site">{{ site() }}</span><span class="detail">{{ detail() }}</span></span>
      </span>
    }
    <button mat-icon-button type="button" class="refresh" (click)="refresh.emit()" [attr.aria-label]="refreshLabel()" title="Mettre à jour ou corriger"><mat-icon svgIcon="sync" /></button>
  `,
  styles: [`
    :host { display: flex; align-items: center; gap: 4px; }
    .pill {
      display: inline-flex; min-width: 0; align-items: center; gap: 10px; padding: 6px 12px 6px 8px; border: 1px solid var(--mat-sys-outline-variant);
      border-radius: 12px; background: var(--mat-sys-surface-container); color: var(--mat-sys-on-surface); text-decoration: none;
    }
    a.pill:hover { background: var(--mat-sys-surface-container-high); }
    a.pill:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: 2px; }
    .pill mat-icon { flex: 0 0 auto; width: 18px; height: 18px; color: var(--mat-sys-on-surface-variant); }
    .value {
      display: inline-flex; min-width: 40px; height: 40px; align-items: center; justify-content: center; border-radius: 8px;
      background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); font: var(--mat-sys-title-medium); font-weight: 700;
    }
    .text { display: flex; min-width: 0; flex-direction: column; }
    .site { font: var(--mat-sys-label-large); }
    .detail { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
    .refresh { color: var(--mat-sys-on-surface-variant); }
  `],
})
export class SourcePillComponent {
  readonly site = input.required<string>()
  readonly value = input.required<string>()
  readonly detail = input.required<string>()
  /** What the value is out of. */
  readonly scale = input.required<number>()
  readonly url = input<string | null>(null)
  readonly refreshLabel = input.required<string>()
  readonly refresh = output()
}
