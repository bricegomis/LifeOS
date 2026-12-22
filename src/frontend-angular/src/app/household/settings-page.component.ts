import { Component, computed, effect, inject, signal } from '@angular/core'
import { toSignal } from '@angular/core/rxjs-interop'
import { BreakpointObserver } from '@angular/cdk/layout'
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { filter, map } from 'rxjs'
import { AuthService } from '@/app/core/auth/auth.service'
import { UsagesService } from '@/app/core/usages/usages.service'
import { NativeSyncService } from '@/app/core/native/native-sync.service'
import { AssistantTipsStore } from '@/app/shared/assistant-tips/assistant-tips.store'
import { HANDSET_QUERY } from '@/app/shared/ui/breakpoints'
import { groupOfFragment, SETTINGS_GROUPS, settingsGroupOf, settingsLines } from './settings-groups'
import { SettingsSummaryService } from './settings-summary.service'

/**
 * Paramètres (2026-12-15, mockup validated): a summary of six groups — Foyer, Usages, Notifications, Calendrier, Assistant, Compte et
 * appareil — each with its state in one line, red when it needs the user. Each group is its own page `/settings/{group}`: on the
 * computer beside the summary (Foyer when none is chosen), on the phone instead of it, with the top bar's back arrow.
 */
@Component({
  selector: 'app-settings-page',
  standalone: true,
  imports: [RouterLink, RouterLinkActive, RouterOutlet, MatButtonModule, MatIconModule],
  providers: [SettingsSummaryService],
  template: `
    <div class="lo-page settings" [class.is-group]="group()">
      @if (!handset() || !group()) {
        <header class="lo-page-head"><h1 class="lo-bar-title">Paramètres</h1></header>
      }
      <div class="layout">
        @if (!handset() || !group()) {
          <nav class="summary" aria-label="Groupes de réglages">
            <div class="lo-list">
              @for (item of groups(); track item.path) {
                <div class="lo-row">
                  <a class="lo-row-main" [routerLink]="['/settings', item.path]" routerLinkActive="is-current" ariaCurrentWhenActive="page">
                    <span class="lo-lead-icon" [class.is-alert]="item.alert" aria-hidden="true"><mat-icon [svgIcon]="item.icon" /></span>
                    <span class="lo-row-text"><span class="lo-row-title">{{ item.title }}</span>
                      @if (item.sub) { <span class="lo-row-sub" [class.alert]="item.alert">{{ item.sub }}</span> }</span>
                    <mat-icon class="chevron" svgIcon="chevron_right" aria-hidden="true" />
                  </a>
                </div>
              }
            </div>
            @if (handset()) {
              <div class="lo-actions">
                <button mat-stroked-button type="button" [disabled]="signingOut()" (click)="signOut()"><mat-icon svgIcon="logout" />Déconnexion</button>
              </div>
              @if (signOutError()) { <p class="lo-error" role="alert">{{ signOutError() }}</p> }
            }
          </nav>
        }
        @if (!handset() || group()) {
          <div class="group"><router-outlet /></div>
        }
      </div>
    </div>
  `,
  styles: [`
    .settings { max-width: 1240px; }
    .layout { display: grid; grid-template-columns: 320px minmax(0, 1fr); align-items: start; gap: 24px; }
    .summary { position: sticky; top: 0; display: flex; flex-direction: column; gap: 12px; }
    .group { min-width: 0; }
    .lo-row-main { min-height: 64px; }
    .lo-row-main.is-current { background: var(--mat-sys-secondary-container); color: var(--mat-sys-on-secondary-container); }
    .lo-row-sub.alert { color: var(--mat-sys-error); }
    .lo-lead-icon.is-alert { background: var(--mat-sys-error-container); color: var(--mat-sys-on-error-container); }
    .chevron { flex: 0 0 auto; color: var(--mat-sys-on-surface-variant); }
    @media (max-width: 760px) {
      .layout { grid-template-columns: minmax(0, 1fr); }
      .summary { position: static; }
      .lo-row-main.is-current { background: transparent; color: inherit; }
    }
  `],
})
export class SettingsPageComponent {
  private readonly router = inject(Router)
  private readonly summary = inject(SettingsSummaryService)
  private readonly tips = inject(AssistantTipsStore)
  private readonly auth = inject(AuthService)
  private readonly usages = inject(UsagesService)
  private readonly nativeSync = inject(NativeSyncService)
  readonly handset = toSignal(inject(BreakpointObserver).observe(HANDSET_QUERY).pipe(map(state => state.matches)),
    { initialValue: globalThis.matchMedia?.(HANDSET_QUERY).matches ?? false })
  private readonly url = toSignal(this.router.events.pipe(filter(event => event instanceof NavigationEnd), map(() => this.router.url)),
    { initialValue: this.router.url })
  readonly group = computed(() => settingsGroupOf(this.url()))
  readonly groups = computed(() => {
    const lines = settingsLines({ ...this.summary.facts(), tipsEnabled: this.tips.prefs().enabled, disabledUsages: this.usages.disabled(), email: this.auth.user()?.email ?? null })
    return SETTINGS_GROUPS.map(group => ({ ...group, ...lines[group.path] }))
  })
  readonly signingOut = signal(false)
  readonly signOutError = signal('')

  constructor() {
    void this.summary.refresh()
    // `/settings` alone: an old anchor (`#outlook`) opens its group; the computer opens Foyer, the phone keeps the summary.
    effect(() => {
      const tree = this.router.parseUrl(this.url())
      if (this.group() || tree.root.children['primary']?.segments.length !== 1) return
      const target = groupOfFragment(tree.fragment) ?? (this.handset() ? null : 'household')
      if (target) void this.router.navigate(['/settings', target], { replaceUrl: true })
    })
  }

  /** On the phone there is no side menu: sign-out lives in the summary. */
  async signOut(): Promise<void> {
    this.signingOut.set(true)
    this.signOutError.set('')
    try {
      await this.nativeSync.purgeAll()
      await this.auth.signOut()
      await this.router.navigateByUrl('/login')
    } catch (error) {
      this.signOutError.set(error instanceof Error ? error.message : 'Impossible de terminer la déconnexion.')
    } finally {
      this.signingOut.set(false)
    }
  }
}
