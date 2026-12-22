import { Component, computed, DestroyRef, effect, ElementRef, HostListener, inject, input, signal, untracked, viewChild } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { claudeUrl, opensByItself, quotedRequest, visibleTip } from '@/app/shared/assistant-tips/assistant-tips'
import { AssistantTipsStore } from '@/app/shared/assistant-tips/assistant-tips.store'

/** How long the bubble opened by itself stays before folding back, unless it is hovered or focused (its timer bar: 9 s). */
const AUTO_CLOSE_MS = 9000
const AUTO_OPEN_DELAY_MS = 900

/**
 * Assistant tips (ADR 0032): a small floating sparkle on the pages where Claude can act through the MCP
 * connector. Its bubble lists example requests, each opening Claude with the request already typed. The
 * bubble opens by itself once per page; « Ne plus montrer ici » and the settings hide the sparkle.
 * Computer: fixed bottom right. Phone: a button of the top bar, beside the bell, where it never covers a button of the page.
 */
@Component({
  selector: 'app-assistant-tip',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink],
  template: `
    @if (tip(); as t) {
      <div class="tip" [class.is-phone]="handset()" [class.beside-panel]="panelOpen()">
        <button #sparkle type="button" class="sparkle" [class.is-new]="auto() && !handset()" (click)="toggle()" [attr.aria-expanded]="open()"
          aria-controls="assistant-tip" aria-label="Demander à Claude : exemples pour cette page" title="Demander à Claude">
          <mat-icon [svgIcon]="open() ? 'close' : 'star_shine'" />
        </button>
        @if (open()) {
          <section id="assistant-tip" class="bubble" role="dialog" aria-labelledby="assistant-tip-title"
            (mouseenter)="hold()" (focusin)="hold()" (keydown.escape)="close(true)">
            <div class="head">
              <mat-icon class="head-icon" svgIcon="star_shine" aria-hidden="true" />
              <div class="head-text">
                <h2 id="assistant-tip-title">Claude peut remplir cette page</h2>
                <p>{{ intro() }}</p>
              </div>
              <button mat-icon-button type="button" class="fold" (click)="close(true)" aria-label="Replier l’astuce" title="Replier">
                <mat-icon svgIcon="close" />
              </button>
            </div>
            <ul class="examples">
              @for (example of t.examples; track example) {
                <li>
                  <a class="example" [href]="link(example)" target="_blank" rel="noopener" title="Ouvrir Claude avec cette demande" (click)="close(false)">
                    <span>{{ quoted(example) }}</span><mat-icon svgIcon="open_in_new" aria-hidden="true" />
                  </a>
                  <button mat-icon-button type="button" (click)="copy(example)" aria-label="Copier la demande" title="Copier">
                    <mat-icon svgIcon="content_copy" />
                  </button>
                </li>
              }
            </ul>
            @if (!connected()) {
              <p class="connect">
                <mat-icon svgIcon="link" aria-hidden="true" /><span>Claude n’est pas encore relié à LifeOS.</span>
                <a mat-button routerLink="/settings/assistant" (click)="close(false)">Le relier</a>
              </p>
            }
            <div class="foot"><button mat-button type="button" (click)="hideHere(t.label)">Ne plus montrer ici</button></div>
            @if (auto()) { <span class="timer" aria-hidden="true"></span> }
          </section>
        }
      </div>
    }
  `,
  styles: [`
    :host { display: contents; }
    .tip { position: fixed; z-index: 6; right: 24px; bottom: calc(24px + env(safe-area-inset-bottom)); }
    /* Computer: the side panel (ADR 0023) takes the right edge; the sparkle stays left of it. */
    .tip.beside-panel { right: calc(min(440px, 40vw) + 24px); }
    /* Phone: a button of the top bar like its neighbours, its bubble under the bar. */
    .tip.is-phone { position: relative; right: auto; bottom: auto; flex: 0 0 auto; }
    .sparkle {
      display: grid; width: 48px; height: 48px; padding: 0; place-items: center; border: 1px solid var(--mat-sys-tertiary-fixed-dim);
      border-radius: 50%; background: var(--mat-sys-tertiary-container); color: var(--mat-sys-on-tertiary-container);
      box-shadow: var(--mat-sys-level2); cursor: pointer;
    }
    .is-phone .sparkle { width: 48px; height: 48px; border: 0; background: transparent; box-shadow: none; color: var(--mat-sys-tertiary); }
    .sparkle:hover { background: color-mix(in srgb, var(--mat-sys-on-tertiary-container) 10%, var(--mat-sys-tertiary-container)); }
    .sparkle:focus-visible { outline: 3px solid var(--mat-sys-tertiary); outline-offset: 2px; }
    .bubble {
      position: absolute; right: 0; bottom: calc(100% + 14px); display: flex; width: 380px; box-sizing: border-box; flex-direction: column;
      gap: 10px; padding: 14px 8px 12px 16px; border: 1px solid var(--mat-sys-tertiary-fixed-dim); border-radius: 16px;
      background: color-mix(in srgb, var(--mat-sys-tertiary-container) 22%, var(--mat-sys-surface-container-lowest));
      box-shadow: var(--mat-sys-level3); transform-origin: bottom right;
    }
    .bubble::after {
      position: absolute; right: 18px; bottom: -7px; width: 12px; height: 12px; border-right: 1px solid var(--mat-sys-tertiary-fixed-dim);
      border-bottom: 1px solid var(--mat-sys-tertiary-fixed-dim); background: inherit; content: ''; transform: rotate(45deg);
    }
    .is-phone .bubble {
      position: fixed; top: calc(64px + env(safe-area-inset-top)); right: 12px; bottom: auto; width: min(420px, calc(100vw - 24px)); white-space: normal;
      transform-origin: top right;
    }
    /* No pointer: the sparkle's place depends on the bell and the search beside it. */
    .is-phone .bubble::after { display: none; }
    .head { display: flex; align-items: flex-start; gap: 10px; }
    .head-icon { flex: 0 0 auto; margin-top: 2px; color: var(--mat-sys-tertiary); }
    .head-text { display: flex; min-width: 0; flex: 1 1 auto; flex-direction: column; gap: 2px; }
    .head h2 { margin: 0; color: var(--mat-sys-on-surface); font: var(--mat-sys-title-small); font-weight: 600; }
    .head p { margin: 0; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
    .fold { flex: 0 0 auto; margin-top: -8px; }
    .examples { display: flex; flex-direction: column; gap: 6px; margin: 0; padding: 0; list-style: none; }
    .examples li { display: flex; align-items: center; gap: 2px; }
    .example {
      display: flex; min-width: 0; min-height: 44px; box-sizing: border-box; flex: 1 1 auto; align-items: center; gap: 8px;
      padding: 6px 10px 6px 12px; border: 1px solid var(--mat-sys-outline-variant); border-radius: 10px;
      background: var(--mat-sys-surface-container-lowest); color: var(--mat-sys-on-surface); font: var(--mat-sys-body-medium); text-decoration: none;
    }
    .example span { flex: 1 1 auto; min-width: 0; }
    .example mat-icon { flex: 0 0 auto; width: 18px; height: 18px; color: var(--mat-sys-tertiary); }
    .example:hover { background: color-mix(in srgb, var(--mat-sys-tertiary-container) 45%, var(--mat-sys-surface-container-lowest)); }
    .example:focus-visible { outline: 2px solid var(--mat-sys-tertiary); outline-offset: 1px; }
    .connect {
      display: flex; align-items: center; gap: 8px; margin: 0 8px 0 0; padding: 2px 2px 2px 10px; border-radius: 10px;
      background: var(--mat-sys-tertiary-container); color: var(--mat-sys-on-tertiary-container); font: var(--mat-sys-body-small);
    }
    .connect span { flex: 1 1 auto; }
    .connect a { flex: 0 0 auto; white-space: nowrap; }
    .connect mat-icon { flex: 0 0 auto; width: 18px; height: 18px; }
    .foot { display: flex; margin-left: -8px; }
    .timer { position: absolute; right: 16px; bottom: 0; left: 16px; height: 2px; overflow: hidden; border-radius: 1px; }
    .timer::after { display: block; height: 100%; background: var(--mat-sys-tertiary); content: ''; }
    @media (prefers-reduced-motion: no-preference) {
      .tip:not(.is-phone) .sparkle { animation: lo-tip-float 4s ease-in-out infinite; }
      .tip:not(.is-phone) .sparkle.is-new { animation: lo-tip-float 4s ease-in-out infinite, lo-tip-ring 1.6s ease-out 3; }
      .bubble { animation: lo-tip-pop 200ms ease-out; }
      .timer::after { animation: lo-tip-shrink 9s linear forwards; }
    }
    @media (prefers-reduced-motion: reduce) { .timer { display: none; } }
    @keyframes lo-tip-float { 0%, 100% { transform: translateY(0); } 50% { transform: translateY(-4px); } }
    @keyframes lo-tip-ring {
      from { box-shadow: 0 0 0 0 color-mix(in srgb, var(--mat-sys-tertiary) 45%, transparent); }
      to { box-shadow: 0 0 0 12px color-mix(in srgb, var(--mat-sys-tertiary) 0%, transparent); }
    }
    @keyframes lo-tip-pop { from { opacity: 0; transform: translateY(10px) scale(.96); } to { opacity: 1; transform: none; } }
    @keyframes lo-tip-shrink { from { width: 100%; } to { width: 0; } }
  `],
})
export class AssistantTipComponent {
  /** Menu page shown (`/recipes`), or null on a page without tip. */
  readonly page = input<string | null>(null)
  readonly handset = input(false)
  readonly panelOpen = input(false)
  private readonly store = inject(AssistantTipsStore)
  private readonly api = inject(LifeosApiService)
  private readonly snack = inject(MatSnackBar)
  private readonly host = inject(ElementRef<HTMLElement>)
  private readonly sparkle = viewChild<ElementRef<HTMLButtonElement>>('sparkle')
  readonly tip = computed(() => visibleTip(this.page(), this.store.prefs()))
  readonly open = signal(false)
  /** Opened by itself: folds back after a while, unless the user turns to it. */
  readonly auto = signal(false)
  /** Whether an assistant is connected to the account; unknown counts as connected (no false alarm). */
  readonly connected = signal(true)
  /** Non-breaking space before the colon, so it never starts a line alone. */
  readonly intro = computed(() => this.connected() ? 'Dans une discussion avec Claude, demande par exemple\u00a0:' : 'Une fois relié à LifeOS, demande-lui par exemple\u00a0:')
  private connectionsLoaded = false
  private openTimer: ReturnType<typeof setTimeout> | undefined
  private closeTimer: ReturnType<typeof setTimeout> | undefined

  constructor() {
    effect(() => {
      const page = this.page()
      untracked(() => this.arrive(page))
    })
    effect(() => { if (this.tip()) untracked(() => void this.loadConnections()) })
    inject(DestroyRef).onDestroy(() => this.clearTimers())
  }

  link(request: string): string { return claudeUrl(request) }

  quoted(request: string): string { return quotedRequest(request) }

  toggle(): void {
    if (this.open()) { this.close(false); return }
    this.clearTimers()
    this.auto.set(false)
    this.open.set(true)
  }

  /** The user turns to the bubble opened by itself: it stays. */
  hold(): void {
    if (!this.auto()) return
    clearTimeout(this.closeTimer)
    this.auto.set(false)
  }

  close(returnFocus: boolean): void {
    this.clearTimers()
    this.open.set(false)
    this.auto.set(false)
    if (returnFocus) this.sparkle()?.nativeElement.focus()
  }

  async copy(request: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(request)
      this.snack.open('Demande copiée\u00a0: colle-la dans Claude.', undefined, { duration: 3000 })
    } catch {
      this.snack.open('Copie impossible ici\u00a0: sélectionne le texte de la demande.', undefined, { duration: 4000 })
    }
  }

  hideHere(label: string): void {
    const page = this.page()
    if (!page) return
    this.close(false)
    this.store.hide(page)
    this.snack.open(`Plus d’astuce sur ${label}. Pour la remettre\u00a0: Paramètres → Assistants connectés.`, undefined, { duration: 5000 })
  }

  /** A click outside folds the bubble. */
  @HostListener('document:click', ['$event'])
  outside(event: MouseEvent): void {
    if (this.open() && event.target instanceof Node && !this.host.nativeElement.contains(event.target)) this.close(false)
  }

  /** A new page: the bubble folds; on a page never visited, it opens by itself after a moment. */
  private arrive(page: string | null): void {
    this.clearTimers()
    this.open.set(false)
    this.auto.set(false)
    if (!page || !opensByItself(page, this.store.prefs())) return
    this.openTimer = setTimeout(() => {
      if (this.page() !== page || !this.tip()) return
      this.store.markSeen(page)
      this.auto.set(true)
      this.open.set(true)
      this.closeTimer = setTimeout(() => { if (this.auto()) this.close(false) }, AUTO_CLOSE_MS)
    }, AUTO_OPEN_DELAY_MS)
  }

  private async loadConnections(): Promise<void> {
    if (this.connectionsLoaded) return
    this.connectionsLoaded = true
    try {
      const connections = await firstValueFrom(this.api.get<unknown[]>('/account/connections'))
      this.connected.set(connections.length > 0)
    } catch {
      this.connected.set(true)
    }
  }

  private clearTimers(): void {
    clearTimeout(this.openTimer)
    clearTimeout(this.closeTimer)
  }
}
