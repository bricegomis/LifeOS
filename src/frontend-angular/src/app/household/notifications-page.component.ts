import { Component, computed, inject, OnInit } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { Router, RouterLink } from '@angular/router'
import { byDay, kindIcon, kindLabel, parisDay, parisTime, pendingIcon, routeOf, type NotificationDto, type PendingItemDto } from '@/app/core/notifications/notification-rules'
import { NotificationsService } from '@/app/core/notifications/notifications.service'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'

/**
 * The bell's page (ADR 0034): « À traiter » first (what stays until treated), then the notifications of the last 30 days by day, unread ones marked; a tap marks it read and
 * opens its page. They are kept even when no device received them.
 */
@Component({
  selector: 'app-notifications-page',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink, SkeletonComponent],
  template: `
    <div class="lo-page is-narrow">
      <header class="lo-page-head">
        <div class="lo-page-title">
          <h1 class="lo-bar-title">Notifications</h1>
          <p class="lo-intro">Ce que LifeOS t’a envoyé ces 30 derniers jours, même quand aucun appareil ne l’a reçu.</p>
        </div>
        <div class="lo-actions">
          @if (unread() || hasProposals()) { <button mat-button type="button" (click)="readAll()"><mat-icon svgIcon="done_all" />Tout marquer comme lu</button> }
          <a mat-button routerLink="/settings/notifications"><mat-icon svgIcon="settings" />Réglages</a>
        </div>
      </header>

      @if (!state()) {
        <app-skeleton [rows]="4" />
      } @else {
        @if (pending().length) {
          <section class="lo-section" aria-label="À traiter">
            <div class="lo-section-head"><h2>À traiter</h2></div>
            <div class="lo-list">
              @for (item of pending(); track item.key) {
                <button type="button" class="lo-row lo-row-main notification" (click)="treat(item)">
                  <span class="lo-lead-icon is-pending" aria-hidden="true"><mat-icon [svgIcon]="pendingIcon(item)" /></span>
                  <span class="lo-row-text">
                    <span class="lo-row-title">{{ item.title }}</span>
                    <span class="lo-row-sub">{{ item.detail }}</span>
                  </span>
                  <mat-icon class="go" svgIcon="chevron_right" aria-hidden="true" />
                </button>
              }
            </div>
          </section>
        }
      @if (!days().length) {
        <p class="lo-empty">Aucune notification. Règle les résumés et les rappels dans les Paramètres.</p>
      } @else {
        @for (day of days(); track day.label) {
          <section class="lo-section" [attr.aria-label]="day.label">
            <div class="lo-section-head"><h2>{{ day.label }}</h2></div>
            <div class="lo-list">
              @for (item of day.items; track item.id) {
                <button type="button" class="lo-row lo-row-main notification" [class.is-unread]="!item.read" (click)="open(item)">
                  <span class="lo-lead-icon" aria-hidden="true"><mat-icon [svgIcon]="icon(item)" /></span>
                  <span class="lo-row-text">
                    <span class="head"><span class="lo-row-title">{{ item.title }}</span><span class="lo-muted when">{{ time(item) }}</span></span>
                    <span class="lo-row-sub body">{{ item.body }}</span>
                    <span class="lo-help">{{ label(item) }}@if (!item.read) { · non lue }</span>
                  </span>
                  @if (!item.read) { <span class="dot" aria-hidden="true"></span> }
                </button>
              }
            </div>
          </section>
        }
      }
      }
    </div>
  `,
  styles: [`
    .notification { width: 100%; align-items: flex-start; border: 0; background: transparent; color: inherit; text-align: left; font: inherit; cursor: pointer; }
    .notification.is-unread .lo-row-title { font-weight: 700; }
    .head { display: flex; align-items: baseline; gap: 8px; }
    .head .lo-row-title { flex: 1 1 auto; }
    .when { flex: 0 0 auto; }
    .body { white-space: pre-line; }
    .is-pending { color: var(--mat-sys-on-tertiary-container); background: var(--mat-sys-tertiary-container); }
    .go { flex: 0 0 auto; align-self: center; margin-right: 8px; color: var(--mat-sys-on-surface-variant); }
    .dot { flex: 0 0 auto; width: 10px; height: 10px; margin: 8px 12px 0 0; border-radius: 50%; background: var(--mat-sys-primary); }
  `],
})
export class NotificationsPageComponent implements OnInit {
  private readonly bell = inject(NotificationsService)
  private readonly router = inject(Router)
  readonly state = this.bell.state
  readonly unread = computed(() => this.state()?.unread ?? 0)
  readonly pending = computed(() => this.state()?.pending ?? [])
  readonly hasProposals = computed(() => this.pending().some(p => p.group === 'proposals'))
  readonly days = computed(() => byDay(this.state()?.items ?? [], parisDay(new Date())))

  ngOnInit(): void { void this.bell.refresh() }

  icon(item: NotificationDto): string { return kindIcon(item.kind) }
  label(item: NotificationDto): string { return kindLabel(item.kind) }
  time(item: NotificationDto): string { return parisTime(item.sentAt) }

  open(item: NotificationDto): void {
    void this.bell.markRead(item.id)
    void this.router.navigateByUrl(routeOf(item.url))
  }

  pendingIcon(item: PendingItemDto): string { return pendingIcon(item.group, item.key) }

  treat(item: PendingItemDto): void {
    void this.bell.markPendingSeen(item)
    void this.router.navigateByUrl(routeOf(item.url))
  }

  readAll(): void { void this.bell.markAllRead() }
}
