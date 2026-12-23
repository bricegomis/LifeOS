import { inject, Injectable } from '@angular/core'
import { MatSnackBar } from '@angular/material/snack-bar'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import type { NotificationDto } from '@/app/core/notifications/notification-rules'
import { NotificationsService } from '@/app/core/notifications/notifications.service'

/** Deletes a notification at once, from the bell or its own page, with « Annuler » for a few seconds instead of a question. */
@Injectable({ providedIn: 'root' })
export class NotificationRemovalService {
  private readonly bell = inject(NotificationsService)
  private readonly snack = inject(MatSnackBar)

  async remove(item: NotificationDto): Promise<void> {
    try {
      await this.bell.remove(item.id)
      this.snack.open('Notification supprimée', 'Annuler', { duration: 6000 }).onAction().subscribe(() => void this.restore(item))
    } catch (error) { this.fail(error) }
  }

  private async restore(item: NotificationDto): Promise<void> {
    try { await this.bell.restore(item.id) } catch (error) { this.fail(error) }
  }

  private fail(error: unknown): void { this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 }) }
}
