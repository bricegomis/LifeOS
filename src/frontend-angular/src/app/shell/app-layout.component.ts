import { BreakpointObserver } from '@angular/cdk/layout'
import { Location } from '@angular/common'
import { Component, computed, DestroyRef, effect, HostListener, inject, OnInit, signal, untracked, viewChild } from '@angular/core'
import { toSignal } from '@angular/core/rxjs-interop'
import { NgTemplateOutlet } from '@angular/common'
import { MatBadgeModule } from '@angular/material/badge'
import { MatBottomSheet } from '@angular/material/bottom-sheet'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { MatListModule } from '@angular/material/list'
import { MatMenuModule } from '@angular/material/menu'
import { MatSidenavContent, MatSidenavModule } from '@angular/material/sidenav'
import { MatToolbarModule } from '@angular/material/toolbar'
import { type IsActiveMatchOptions, NavigationEnd, NavigationStart, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router'
import { filter, firstValueFrom, map } from 'rxjs'
import { AuthService } from '@/app/core/auth/auth.service'
import { SignOutService } from '@/app/core/auth/sign-out.service'
import { DayService } from '@/app/core/navigation/day.service'
import { dayTitle, parisToday } from '@/app/core/paris-day'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { NativeSyncService } from '@/app/core/native/native-sync.service'
import { readSeenRelease, RELEASES, unseenReleases, writeSeenRelease } from '@/app/core/release-notes/release-notes'
import { badgeCount } from '@/app/core/notifications/notification-rules'
import { NotificationsService } from '@/app/core/notifications/notifications.service'
import { SwPush } from '@angular/service-worker'
import { ActiveInViewDirective } from '@/app/shared/ui/active-in-view.directive'
import { HANDSET_QUERY } from '@/app/shared/ui/breakpoints'
import { MatDialog } from '@angular/material/dialog'
import { openReleaseNotes } from '@/app/shared/release-notes/release-notes-dialog.component'
import { PanelEvents } from '@/app/shared/ui/panel-events'
import { QuickCaptureService } from '@/app/shared/quick-capture/quick-capture.service'
import { UsagesService } from '@/app/core/usages/usages.service'
import { waitingText } from '@/app/core/offline/offline-rules'
import { OfflineService } from '@/app/core/offline/offline.service'
import { MatSnackBar } from '@angular/material/snack-bar'
import { AssistantTipComponent } from './assistant-tip.component'
import { CommandPaletteComponent } from './command-palette.component'
import { MoreSheetComponent, type MoreSheetData, type MoreSheetResult } from './more-sheet.component'
import {
  assistantTipPage, fallbackBackPath, isDetailPage, navigationBlocks, openBlocksAfterNavigation, pageTitle, panelFullPage, panelOf, phoneChips, phoneTabs, phoneTabOf, readMenuOpen,
  type PhoneTab, writeMenuOpen,
} from './navigation'


@Component({
  selector: 'app-layout',
  standalone: true,
  imports: [ActiveInViewDirective, AssistantTipComponent, MatBadgeModule, MatButtonModule, NgTemplateOutlet, MatIconModule, MatListModule, MatMenuModule, MatSidenavModule, MatToolbarModule, RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './app-layout.component.html',
  styleUrl: './app-layout.component.css',
})
export class AppLayoutComponent implements OnInit {
  readonly auth = inject(AuthService)
  private readonly router = inject(Router)
  private readonly location = inject(Location)
  private readonly api = inject(LifeosApiService)
  private readonly nativeSync = inject(NativeSyncService)
  private readonly signOutService = inject(SignOutService)
  private readonly usages = inject(UsagesService)
  readonly blocks = computed(() => navigationBlocks(this.usages.off()))
  readonly handset = toSignal(inject(BreakpointObserver).observe(HANDSET_QUERY).pipe(map(state => state.matches)),
    { initialValue: globalThis.matchMedia?.(HANDSET_QUERY).matches ?? false })
  /** Desktop menu shown or hidden (remembered). The phone has no side menu: a tab bar and the « Plus » sheet (ADR 0023). */
  readonly desktopOpen = signal(readMenuOpen())
  readonly menuOpened = computed(() => !this.handset() && this.desktopOpen())
  readonly tabs = computed(() => phoneTabs(this.usages.off()))
  private readonly sheet = inject(MatBottomSheet)
  private readonly url = signal(this.router.url)
  /** The only scrolling area of the app; brought back to the top when the page changes. */
  private readonly content = viewChild(MatSidenavContent)
  private readonly today = inject(DayService).today
  /** The home page is titled with the date (ADR 0021). */
  readonly home = computed(() => pathOf(this.url()) === '/today')
  readonly title = computed(() => this.home() ? dayTitle(this.today()) : pageTitle(this.url()))
  /** Phone: a detail page shows a back arrow in the top bar instead of the menu button. */
  readonly detail = computed(() => this.handset() && isDetailPage(this.url()))
  readonly activeTab = computed(() => phoneTabOf(this.url(), this.tabs()))
  /** The computer's side panel (ADR 0023): `todo/7` while open. */
  readonly panel = computed(() => this.handset() ? null : panelOf(this.url()))
  readonly fullPage = computed(() => panelFullPage(this.panel() ?? ''))
  /** Menu page whose assistant tip may show (ADR 0032). */
  readonly tipPage = computed(() => assistantTipPage(this.url()))
  private readonly dialog = inject(MatDialog)
  private readonly panelEvents = inject(PanelEvents)
  readonly offline = inject(OfflineService)
  readonly capture = inject(QuickCaptureService)
  private readonly snack = inject(MatSnackBar)
  /** « Hors ligne · données de 7 h 40 · 2 coches en attente » (ADR 0024). */
  readonly offlineText = computed(() => {
    const since = this.offline.staleSince()
    return [
      this.offline.online() ? 'Envoi en cours' : 'Hors ligne',
      since ? `données de ${new Intl.DateTimeFormat('fr-FR', { hour: 'numeric', minute: '2-digit' }).format(new Date(since)).replace(':', ' h ')}` : '',
      waitingText(this.offline.queue()),
    ].filter(Boolean).join(' · ')
  })
  /** Menu links: what follows « ? » (a library's tab, a search) never makes a page inactive. */
  readonly exactPath: IsActiveMatchOptions = { paths: 'exact', queryParams: 'ignored', matrixParams: 'ignored', fragment: 'ignored' }
  readonly withSubPages: IsActiveMatchOptions = { ...this.exactPath, paths: 'subset' }
  /** Phone: the pages of the current domain as chips; none on a detail page. */
  readonly chips = computed(() => this.handset() ? phoneChips(this.url()) : null)
  /** Last page opened in each tab, so a tab reopens where it was left. */
  private readonly lastByTab = new Map<string, string>()
  /** Scroll position of each page, given back when a tab brings it back. */
  private readonly scrollByUrl = new Map<string, number>()
  private restoreScroll = false
  /** Only the block of the current page is open on arrival; a block unfolded by hand stays until the next page. */
  readonly openBlocks = signal(openBlocksAfterNavigation(this.router.url))
  /** Pages opened inside the app since it started: the back arrow uses the history only when there is one. */
  private pagesSeen = 0
  readonly pendingReceipts = signal(0)
  private readonly bell = inject(NotificationsService)
  /** The bell's badge (ADR 0034): unread notifications plus what waits to be treated. */
  readonly unread = computed(() => badgeCount(this.bell.state()))
  readonly bellLabel = computed(() => this.unread() ? `Notifications, ${this.unread()} à voir` : 'Notifications')
  readonly signOutError = signal('')
  readonly email = computed(() => this.auth.user()?.email ?? '')
  readonly initial = computed(() => (this.email()[0] ?? 'L').toLocaleUpperCase('fr'))

  constructor() {
    const starts = this.router.events.pipe(filter(event => event instanceof NavigationStart)).subscribe(() => {
      this.scrollByUrl.set(this.router.url, this.content()?.measureScrollOffset('top') ?? 0)
    })
    const subscription = this.router.events.pipe(filter(event => event instanceof NavigationEnd)).subscribe(() => {
      const samePage = pathOf(this.url()) === pathOf(this.router.url)
      const panelClosed = panelOf(this.url()) !== null && panelOf(this.router.url) === null
      this.url.set(this.router.url)
      if (panelClosed) this.panelEvents.notify()
      if (!samePage) {
        this.scrollAfterNavigation()
        this.openBlocks.set(openBlocksAfterNavigation(this.router.url))
        this.pagesSeen++
      }
      this.lastByTab.set(phoneTabOf(this.router.url, this.tabs()), this.router.url)
      void this.refreshPendingReceipts()
      void this.bell.refresh()
    })
    // A notification received, or the app brought back to the screen, may change the bell's count; coming back also sends the waiting ticks.
    const pushes = inject(SwPush).messages.subscribe(() => void this.bell.refresh())
    const visible = (): void => { if (document.visibilityState === 'visible') { void this.bell.refresh(); void this.offline.replay() } }
    document.addEventListener('visibilitychange', visible)
    inject(DestroyRef).onDestroy(() => {
      subscription.unsubscribe(); starts.unsubscribe(); pushes.unsubscribe()
      document.removeEventListener('visibilitychange', visible)
    })
    // The floating + and the snack bars rise above the tab bar.
    effect(() => document.body.classList.toggle('lo-has-tabbar', this.handset()))
    // The session ended while the page was open (refused token, sign-out in another tab): sign in again, then come back here.
    effect(() => {
      if (!this.auth.ready() || this.auth.authenticated()) return
      untracked(() => void this.router.navigate(['/login'], { queryParams: { redirect: this.router.url } }))
    })
    // Ticks the API refused when they were sent again (ADR 0024).
    effect(() => {
      const refused = this.offline.refused()
      if (refused.length) this.snack.open(`Non enregistré : ${refused.join(', ')}`, undefined, { duration: 8000 })
    })
  }

  ngOnInit(): void {
    void this.nativeSync.initListeners()
    void this.nativeSync.syncNativeState()
    void this.refreshPendingReceipts()
    void this.bell.refresh()
    void this.offline.replay()
    this.showReleaseNotes()
    // Once the page is shown: « Noter » then opens with its keyboard.
    setTimeout(() => void this.capture.prepare().catch(() => undefined), 2000)
  }

  /** The « Nouveautés » window after an update (ADR 0024), until it is closed once on this device. */
  private showReleaseNotes(): void {
    const unseen = unseenReleases(RELEASES, readSeenRelease())
    if (!unseen.length) return
    openReleaseNotes(this.dialog, unseen).afterClosed().subscribe(() => writeSeenRelease(unseen[0]!.id))
  }

  isOpen(blockId: string): boolean { return this.openBlocks().has(blockId) }

  toggleBlock(blockId: string): void {
    this.openBlocks.update(open => {
      const next = new Set(open)
      if (next.has(blockId)) next.delete(blockId)
      else next.add(blockId)
      return next
    })
  }

  toggleMenu(): void { this.setDesktop(!this.desktopOpen()) }

  /** Ctrl K (⌘ K on a Mac) anywhere opens the palette. */
  @HostListener('document:keydown', ['$event'])
  shortcut(event: KeyboardEvent): void {
    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
      event.preventDefault()
      this.openPalette()
    }
  }

  openPalette(): void {
    if (this.dialog.openDialogs.some(ref => ref.componentInstance instanceof CommandPaletteComponent)) return
    const ref = this.dialog.open<CommandPaletteComponent, unknown, string>(CommandPaletteComponent, {
      width: 'min(560px, calc(100vw - 32px))', position: { top: '12vh' }, autoFocus: 'input', ariaLabel: 'Rechercher ou aller à',
    })
    ref.afterClosed().subscribe(link => { if (link) void this.router.navigateByUrl(link) })
  }

  closePanel(): void { void this.router.navigate([{ outlets: { panel: null } }]) }

  /**
   * A tab of the phone: another tab reopens the page left there, with its scroll position; the
   * current tab goes back to its first page. « Plus » opens its sheet.
   */
  openTab(tab: PhoneTab): void {
    if (!tab.path) { this.openMore(); return }
    const current = this.activeTab() === tab.id
    const target = current ? tab.path : this.lastByTab.get(tab.id) ?? tab.path
    this.restoreScroll = !current
    void this.router.navigateByUrl(target)
  }

  private openMore(): void {
    const today = parisToday()
    const ref = this.sheet.open<MoreSheetComponent, MoreSheetData, MoreSheetResult>(MoreSheetComponent, {
      data: { today, month: today.slice(0, 7), tabs: this.tabs().map(tab => tab.id) }, ariaLabel: 'Plus',
    })
    ref.afterDismissed().subscribe(result => { if (result === 'sign-out') void this.signOut() })
  }

  /** Top of the new page, or the position it was left at when a tab brings it back (once its data has arrived). */
  private scrollAfterNavigation(): void {
    const top = this.restoreScroll ? this.scrollByUrl.get(this.router.url) ?? 0 : 0
    this.restoreScroll = false
    this.content()?.scrollTo({ top: 0 })
    if (top) for (const delay of [60, 400]) setTimeout(() => this.content()?.scrollTo({ top }), delay)
  }

  private setDesktop(open: boolean): void {
    this.desktopOpen.set(open)
    writeMenuOpen(open)
  }

  /** Back arrow of a detail page: the previous page, or the domain's first page when the app opened here. */
  back(): void {
    if (this.pagesSeen > 1) this.location.back()
    else void this.router.navigateByUrl(fallbackBackPath(this.router.url))
  }

  /** Badge of the Tickets entry: receipts still waiting for their prices. */
  private async refreshPendingReceipts(): Promise<void> {
    if (this.usages.off().has('food')) return
    try {
      const receipts = await firstValueFrom(this.api.get<{ status: string }[]>('/food/receipts'))
      this.pendingReceipts.set(receipts.filter(receipt => receipt.status === 'pending').length)
    } catch {
      this.pendingReceipts.set(0)
    }
  }

  async signOut(): Promise<void> {
    this.signOutError.set('')
    try {
      await this.signOutService.signOut()
    } catch (error) {
      this.signOutError.set(error instanceof Error ? error.message : 'Impossible de terminer la déconnexion.')
    }
  }
}

/** URL without its query string nor the side panel: a filter change or opening the panel is not a new page. */
function pathOf(url: string): string {
  return url.split(/[?#(]/)[0] ?? ''
}
