import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { Router, RouterLink } from '@angular/router'
import { dayTimeLabel, kindIcon, kindLabel, openLabel, parisDay, routeOf, type NotificationDto } from '@/app/core/notifications/notification-rules'
import { NotificationsService } from '@/app/core/notifications/notifications.service'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { NotificationRemovalService } from './notification-removal.service'

/**
 * One notification (ADR 0034), opened by a tap on it, on the device or in the bell: its whole message, a button to the page
 * it is about and one to delete it. Opening it marks it read.
 */
@Component({
  selector: 'app-notification-page',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink, SkeletonComponent],
  template: `
    <div class="lo-page is-narrow">
      @if (item(); as n) {
        <header class="head">
          <a mat-icon-button class="lo-back-link" routerLink="/notifications" aria-label="Retour aux notifications"><mat-icon svgIcon="arrow_back" /></a>
          <span class="lo-lead-icon" aria-hidden="true"><mat-icon [svgIcon]="icon()" /></span>
          <div class="head-text">
            <h1>{{ n.title }}</h1>
            <p class="lo-muted">{{ kind() }} · {{ when() }}</p>
          </div>
        </header>
        <p class="lo-card body">{{ n.body }}</p>
        <div class="lo-actions">
          <a mat-flat-button [routerLink]="target()"><mat-icon svgIcon="open_in_new" />{{ openLabel() }}</a>
          <button mat-stroked-button type="button" (click)="remove(n)"><mat-icon svgIcon="delete" />Supprimer</button>
        </div>
      } @else if (outcome() === 'missing') {
        <p class="lo-empty" role="alert">Cette notification n’existe plus : elle a été supprimée ou date de plus de 30 jours.</p>
        <div class="lo-actions"><a mat-button routerLink="/notifications">Voir les notifications</a></div>
      } @else if (outcome() === 'failed') {
        <p class="lo-empty" role="alert">Impossible de charger la notification.</p>
        <div class="lo-actions"><button mat-stroked-button type="button" (click)="load()">Réessayer</button></div>
      } @else {
        <app-skeleton variant="page" />
      }
    </div>
  `,
  styles: [`
    .head { display: flex; align-items: center; gap: 12px; }
    .head-text { flex: 1 1 auto; min-width: 0; }
    .head-text h1, .head-text p { margin: 0; overflow-wrap: anywhere; }
    .body { margin: 0; padding: 16px; white-space: pre-line; overflow-wrap: anywhere; font: var(--mat-sys-body-large); }
  `],
})
export class NotificationPageComponent {
  private readonly bell = inject(NotificationsService)
  private readonly removal = inject(NotificationRemovalService)
  private readonly router = inject(Router)
  readonly id = input.required<string>()
  readonly item = computed(() => this.bell.state()?.items.find(item => item.id === this.id()) ?? null)
  readonly icon = computed(() => kindIcon(this.item()!.kind))
  readonly kind = computed(() => kindLabel(this.item()!.kind))
  readonly when = computed(() => dayTimeLabel(this.item()!.sentAt, parisDay(new Date())))
  readonly target = computed(() => this.router.parseUrl(routeOf(this.item()!.url)))
  readonly openLabel = computed(() => openLabel(this.item()!.url))
  /** What the last reading said when the notification is not in the list. */
  readonly outcome = signal<'loading' | 'missing' | 'failed'>('loading')

  constructor() {
    // Another notification tapped while this page is open keeps the component and changes its id.
    effect(() => { this.id(); untracked(() => void this.load()) })
    effect(() => {
      const item = this.item()
      if (item && !item.read) untracked(() => void this.bell.markRead(item.id))
    })
  }

  /** Back to the list first, in place of this page: the message is gone. */
  async remove(item: NotificationDto): Promise<void> {
    await this.router.navigateByUrl('/notifications', { replaceUrl: true })
    await this.removal.remove(item)
  }

  async load(): Promise<void> {
    this.outcome.set('loading')
    this.outcome.set(await this.bell.refresh() ? 'missing' : 'failed')
  }
}
