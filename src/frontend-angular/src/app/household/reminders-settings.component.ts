import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatSlideToggleModule } from '@angular/material/slide-toggle'
import { MatSnackBar } from '@angular/material/snack-bar'
import { SwPush } from '@angular/service-worker'
import { Capacitor } from '@capacitor/core'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { SettingsSummaryService } from './settings-summary.service'
import { MAX_ROUTINE_NUDGES, nextNudge, nudgeTimes, pushBlocker, timeField, timesInOrder, timeValue, type ReminderSettings } from './reminder-rules'
import { UsagesService } from '@/app/core/usages/usages.service'

/**
 * Paramètres › Notifications (ADR 0024, ADR 0034): the times of the three summaries, chosen by the user (none, no summary),
 * what goes in them, what is sent alone at its time, and the subscription of this device through Web Push. Without VAPID
 * keys on the server the settings still feed the bell.
 */
@Component({
  selector: 'app-reminders-settings',
  standalone: true,
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatSlideToggleModule, SkeletonComponent],
  template: `
    <section id="notifications" class="lo-panel" aria-labelledby="reminders-title">
      <div class="lo-page-title">
        <h2 id="reminders-title">Notifications</h2>
        <p class="lo-muted">Un résumé à chaque moment de la journée, à l’heure que tu choisis, seulement s’il reste quelque chose à cocher ;
          sans heure, pas de résumé à ce moment. Ce qui a une heure part seul, à son heure. Tout reste 30 jours dans la cloche.</p>
      </div>
      @if (!settings()) {
        <app-skeleton [rows]="2" />
      } @else {
        @if (!settings()!.available) {
          <p class="lo-notice">Notifications indisponibles sur l’appareil : le serveur n’a pas ses clés Web Push. La cloche marche quand même.</p>
        }
        <form class="reminders" (ngSubmit)="save()" aria-label="Réglages des rappels">
          <div class="times">
            <mat-form-field appearance="outline" subscriptSizing="dynamic">
              <mat-label>Matin</mat-label><input matInput type="time" name="morning" [(ngModel)]="morning" />
            </mat-form-field>
            <mat-form-field appearance="outline" subscriptSizing="dynamic">
              <mat-label>Midi</mat-label><input matInput type="time" name="noon" [(ngModel)]="noon" />
            </mat-form-field>
            <mat-form-field appearance="outline" subscriptSizing="dynamic">
              <mat-label>Soir</mat-label><input matInput type="time" name="evening" [(ngModel)]="evening" />
            </mat-form-field>
          </div>
          <h3>Dans les résumés</h3>
          @if (health()) { <mat-slide-toggle name="supplements" [(ngModel)]="supplements">Compléments du moment</mat-slide-toggle> }
          @if (sport()) { <mat-slide-toggle name="sport" [(ngModel)]="sportRoutines">Routines sportives prévues</mat-slide-toggle> }
          @if (tasksOn()) { <mat-slide-toggle name="tasks" [(ngModel)]="tasks">Tâches du jour (le matin)</mat-slide-toggle> }
          <mat-slide-toggle name="recap" [(ngModel)]="eveningRecap">Bilan du soir</mat-slide-toggle>
          @if (sport()) { <mat-slide-toggle name="goals" [(ngModel)]="goals">Objectifs de la semaine en danger (le soir)</mat-slide-toggle> }
          <h3>Seules, à leur heure</h3>
          <mat-slide-toggle name="timed" [(ngModel)]="timedTasks">Tâches et séances avec une heure (todos, routines du foyer et séances du semainier, selon « Me prévenir »)</mat-slide-toggle>
          @if (sport()) {
          <div class="streak">
            <mat-slide-toggle name="streakOn" [(ngModel)]="streakOn">Série en jeu (défis et routines sportives pas encore faits)</mat-slide-toggle>
            @if (streakOn) {
              <mat-form-field appearance="outline" subscriptSizing="dynamic">
                <mat-label>Heure</mat-label><input matInput type="time" name="streakAt" [(ngModel)]="streakAt" />
              </mat-form-field>
            }
          </div>
          <div class="nudges" role="group" aria-labelledby="nudges-label">
            <p id="nudges-label">Routines à avancer <span class="lo-muted">— un rappel à ces heures si tes routines sportives du jour sont en retard ; sans heure, aucun</span></p>
            <div class="nudge-times">
              @for (nudge of nudges; track nudge) {
                <div class="nudge">
                  <mat-form-field appearance="outline" subscriptSizing="dynamic">
                    <mat-label>Heure</mat-label><input matInput type="time" [name]="'nudge' + nudge.id" [(ngModel)]="nudge.time" />
                  </mat-form-field>
                  <button mat-icon-button type="button" [attr.aria-label]="'Retirer le rappel de ' + nudge.time" (click)="removeNudge(nudge.id)"><mat-icon svgIcon="close" /></button>
                </div>
              }
            </div>
            @if (nudges.length < maxNudges) {
              <div><button mat-button type="button" (click)="addNudge()"><mat-icon svgIcon="add" />Ajouter une heure</button></div>
            }
          </div>
          }
          <h3>À traiter, compté dans le résumé du matin</h3>
          <p class="lo-muted">Ces éléments restent en tête de la cloche tant qu’ils ne sont pas traités, même coupés ici.</p>
          <mat-slide-toggle name="proposals" [(ngModel)]="pendingProposals">Propositions de Claude (repas et séances du Semainier, recettes, exercices, films et séries, jeux de société, jeux vidéo)</mat-slide-toggle>
          <mat-slide-toggle name="garmin" [(ngModel)]="pendingGarmin">Garmin sans synchronisation depuis 24 h, Outlook pas mis à jour depuis 1 h, séances du semainier à valider</mat-slide-toggle>
          @if (budget()) { <mat-slide-toggle name="bank" [(ngModel)]="pendingBank">Relevé bancaire du mois passé, à partir du 5</mat-slide-toggle> }
          <h3>Claude</h3>
          <mat-slide-toggle name="claude" [(ngModel)]="claudeMessages">Messages de Claude (par exemple le point du soir sur demain, 5 par jour au plus)</mat-slide-toggle>
          <div class="lo-actions">
            <button mat-flat-button type="submit" [disabled]="busy()"><mat-icon svgIcon="check" />Enregistrer</button>
          </div>
        </form>

        @if (settings()!.available) {
        <div class="device">
          <p class="lo-muted">
            @if (subscribed()) { Cet appareil reçoit les notifications. }
            @else if (blocker()) { {{ blocker() }} }
            @else { Cet appareil ne reçoit pas encore les notifications. }
            {{ settings()!.devices }} appareil{{ settings()!.devices > 1 ? 's' : '' }} abonné{{ settings()!.devices > 1 ? 's' : '' }}.
          </p>
          <div class="lo-actions">
            @if (subscribed()) {
              <button mat-stroked-button type="button" [disabled]="busy()" (click)="unsubscribe()"><mat-icon svgIcon="notifications_off" />Couper sur cet appareil</button>
              <button mat-button type="button" [disabled]="busy()" (click)="test()"><mat-icon svgIcon="send" />Envoyer un essai</button>
            } @else if (!blocker()) {
              <button mat-flat-button type="button" [disabled]="busy()" (click)="subscribe()"><mat-icon svgIcon="notifications" />Activer sur cet appareil</button>
            }
          </div>
        </div>
        }
      }
    </section>
  `,
  styles: [`
    .lo-page-title h2 { margin: 0; font: var(--mat-sys-title-medium); font-weight: 600; }
    .reminders { display: grid; gap: 12px; }
    .reminders h3 { margin: 8px 0 0; font: var(--mat-sys-title-small); }
    .times { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
    .streak { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 16px; }
    .streak mat-form-field { width: 140px; }
    .nudges { display: grid; gap: 8px; }
    .nudges p { margin: 0; }
    .nudge-times { display: flex; flex-wrap: wrap; gap: 8px 16px; }
    .nudge { display: flex; align-items: center; }
    .nudge mat-form-field { width: 130px; }
    .device { display: grid; gap: 8px; margin-top: 16px; }
  `],
})
export class RemindersSettingsComponent implements OnInit {
  private readonly usages = inject(UsagesService)
  /** Only the switches of what the account uses are shown (ADR 0044); the hidden ones keep their value. */
  readonly health = computed(() => !this.usages.off().has('health'))
  readonly sport = computed(() => !this.usages.off().has('sport'))
  readonly tasksOn = computed(() => !this.usages.off().has('tasks'))
  readonly budget = computed(() => !this.usages.off().has('budget'))
  private readonly api = inject(LifeosApiService)
  private readonly push = inject(SwPush)
  private readonly snack = inject(MatSnackBar)
  private readonly summary = inject(SettingsSummaryService, { optional: true })
  readonly settings = signal<ReminderSettings | null>(null)
  readonly busy = signal(false)
  readonly subscribed = signal(false)
  readonly blocker = signal<string | null>(null)
  morning = ''
  noon = ''
  evening = ''
  supplements = true
  sportRoutines = true
  tasks = true
  eveningRecap = true
  timedTasks = true
  goals = true
  streakOn = true
  streakAt = '20:00'
  /** Times of « Routines à avancer » being edited; the id keeps each field in place while its time changes. */
  nudges: { id: number, time: string }[] = []
  readonly maxNudges = MAX_ROUTINE_NUDGES
  private nudgeId = 0
  pendingProposals = true
  pendingGarmin = true
  pendingBank = true
  claudeMessages = true

  async ngOnInit(): Promise<void> {
    const ios = /iPad|iPhone|iPod/.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1)
    const standalone = matchMedia('(display-mode: standalone)').matches || (navigator as { standalone?: boolean }).standalone === true
    this.blocker.set(pushBlocker({ serviceWorker: this.push.isEnabled, pushManager: 'PushManager' in window, standalone, ios,
      native: Capacitor.isNativePlatform() }))
    if (this.push.isEnabled) this.push.subscription.subscribe(subscription => this.subscribed.set(subscription !== null))
    try { this.apply(await firstValueFrom(this.api.get<ReminderSettings>('/reminders/settings'))) }
    catch (error) { this.snack.open(apiErrorMessage(error), 'OK', { duration: 5000 }) }
  }

  private apply(settings: ReminderSettings): void {
    this.settings.set(settings)
    this.summary?.update({ reminders: settings })
    this.morning = timeField(settings.morningAt)
    this.noon = timeField(settings.noonAt)
    this.evening = timeField(settings.eveningAt)
    this.supplements = settings.supplements
    this.sportRoutines = settings.sportRoutines
    this.tasks = settings.tasks
    this.eveningRecap = settings.eveningRecap
    this.timedTasks = settings.timedTasks
    this.goals = settings.goals
    this.streakOn = settings.streakAt !== null
    this.streakAt = timeField(settings.streakAt) || '20:00'
    this.nudges = settings.routineNudgesAt.map(time => this.nudge(timeField(time)))
    this.pendingProposals = settings.pendingProposals
    this.pendingGarmin = settings.pendingGarmin
    this.pendingBank = settings.pendingBank
    this.claudeMessages = settings.claudeMessages
  }

  private nudge(time: string): { id: number, time: string } { return { id: this.nudgeId++, time } }

  addNudge(): void { this.nudges = [...this.nudges, this.nudge(nextNudge(this.nudges.map(n => n.time)))] }

  removeNudge(id: number): void { this.nudges = this.nudges.filter(n => n.id !== id) }

  async save(): Promise<void> {
    if (!timesInOrder(this.morning, this.noon, this.evening)) {
      this.snack.open('Les heures vont dans l’ordre : matin, midi, soir.', 'OK', { duration: 5000 })
      return
    }
    await this.run('Notifications enregistrées.', async () => this.apply(await firstValueFrom(this.api.put<ReminderSettings>('/reminders/settings', {
      morningAt: timeValue(this.morning), noonAt: timeValue(this.noon), eveningAt: timeValue(this.evening), supplements: this.supplements,
      sportRoutines: this.sportRoutines, tasks: this.tasks, eveningRecap: this.eveningRecap, timedTasks: this.timedTasks,
      streakAt: this.streakOn ? timeValue(this.streakAt) : null, goals: this.goals, pendingProposals: this.pendingProposals,
      pendingGarmin: this.pendingGarmin, pendingBank: this.pendingBank, claudeMessages: this.claudeMessages,
      routineNudgesAt: nudgeTimes(this.nudges.map(n => n.time)),
    }))))
  }

  async subscribe(): Promise<void> {
    const key = this.settings()?.publicKey
    if (!key) return
    await this.run('Notifications activées sur cet appareil.', async () => {
      const subscription = await this.push.requestSubscription({ serverPublicKey: key })
      await firstValueFrom(this.api.post('/reminders/devices', subscription.toJSON()))
      await this.reload()
    }, 'Notifications refusées : autorise-les dans les réglages de l’appareil.')
  }

  async unsubscribe(): Promise<void> {
    await this.run('Notifications coupées sur cet appareil.', async () => {
      const subscription = await firstValueFrom(this.push.subscription)
      if (subscription) {
        await firstValueFrom(this.api.delete(`/reminders/devices?endpoint=${encodeURIComponent(subscription.endpoint)}`)).catch(() => undefined)
        await this.push.unsubscribe()
      }
      await this.reload()
    })
  }

  async test(): Promise<void> {
    await this.run('Essai envoyé.', async () => { await firstValueFrom(this.api.post('/reminders/test')) })
  }

  private async reload(): Promise<void> {
    this.apply(await firstValueFrom(this.api.get<ReminderSettings>('/reminders/settings')))
  }

  private async run(done: string, action: () => Promise<void>, fallback = 'Action impossible.'): Promise<void> {
    this.busy.set(true)
    try {
      await action()
      this.snack.open(done, undefined, { duration: 3000 })
    } catch (error) {
      this.snack.open(error instanceof DOMException ? fallback : apiErrorMessage(error), 'OK', { duration: 6000 })
    } finally {
      this.busy.set(false)
    }
  }
}
