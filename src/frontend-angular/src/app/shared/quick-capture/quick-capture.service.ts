import { BreakpointObserver } from '@angular/cdk/layout'
import { computed, inject, Injectable, signal } from '@angular/core'
import { MatBottomSheet } from '@angular/material/bottom-sheet'
import { MatDialog } from '@angular/material/dialog'
import { MatSnackBar } from '@angular/material/snack-bar'
import { Router } from '@angular/router'
import { DayService } from '@/app/core/navigation/day.service'
import { UsagesService } from '@/app/core/usages/usages.service'
import { HANDSET_QUERY } from '@/app/shared/ui/breakpoints'
import { captureKinds, type CaptureKind } from './quick-capture'
import type { QuickCaptureComponent, QuickCaptureResult } from './quick-capture.component'

/** « Noter » (ADR 0023, ADR 0046), opened from the top bar of every page: a bottom sheet on the phone, a small window on the computer. */
@Injectable({ providedIn: 'root' })
export class QuickCaptureService {
  private readonly sheet = inject(MatBottomSheet)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  private readonly breakpoints = inject(BreakpointObserver)
  private readonly usages = inject(UsagesService)
  private readonly today = inject(DayService).today
  readonly available = computed(() => captureKinds(this.usages.off()).length > 0)
  /** Goes up when something was added, so the home page reads its list again. */
  readonly saved = signal(0)
  private component: typeof QuickCaptureComponent | null = null
  private opened = false

  /** Loads the sheet ahead: the phone opens its keyboard only for a field focused during the tap. */
  async prepare(): Promise<void> { this.component ??= (await import('./quick-capture.component')).QuickCaptureComponent }

  async open(kind: CaptureKind): Promise<void> {
    if (this.opened) return
    this.opened = true
    if (!this.component) {
      try { await this.prepare() } catch (error) { this.opened = false; throw error }
    }
    const component = this.component!
    const data = { today: this.today(), kind }
    if (this.breakpoints.isMatched(HANDSET_QUERY)) {
      const ref = this.sheet.open<QuickCaptureComponent, unknown, QuickCaptureResult>(component, { ariaLabel: 'Noter', autoFocus: 'textarea, input' })
      ref.instance.data = data
      ref.instance.close = result => ref.dismiss(result)
      ref.componentRef?.changeDetectorRef.detectChanges()
      ref.afterDismissed().subscribe(result => this.captured(result))
    } else {
      const ref = this.dialog.open<QuickCaptureComponent, unknown, QuickCaptureResult>(component, {
        width: 'min(480px, calc(100vw - 32px))', autoFocus: 'textarea, input', ariaLabel: 'Noter',
      })
      ref.componentInstance.data = data
      ref.componentInstance.close = result => ref.close(result)
      ref.afterClosed().subscribe(result => this.captured(result))
    }
  }

  private captured(result: QuickCaptureResult | undefined): void {
    this.opened = false
    if (!result) return
    if ('saved' in result) {
      const { link } = result
      this.snack.open(result.saved, link ? 'Ouvrir' : undefined, { duration: link ? 6000 : 4000 }).onAction().subscribe(() => { if (link) void this.router.navigateByUrl(link) })
      this.saved.update(count => count + 1)
    } else if (result.details === 'todo') {
      void this.router.navigate(['/tasks'], { queryParams: { new: result.title, due: result.dueOn ?? '' } })
    } else {
      void this.router.navigate(['/health/symptoms'])
    }
  }
}
