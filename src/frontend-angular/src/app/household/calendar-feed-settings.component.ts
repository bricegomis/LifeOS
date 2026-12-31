import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { ConfirmService } from '@/app/shared/ui/confirm'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { apiBaseUrl } from '@/environments/environment'
import { SettingsSummaryService } from './settings-summary.service'
import { calendarFeeds as feeds, calendarFeedUrl, type CalendarFeedDto } from './calendar-feed-rules'

/**
 * Paramètres › Adresse .ics (ADR 0037), folded under the Outlook.com sync (ADR 0038): the secret address a calendar subscribes to, to show
 * the household's accepted meals and planned sessions beside the other appointments. Copy, regenerate (the old address stops
 * answering) and disable; when a calendar last read it, to see how often it comes.
 */
@Component({
  selector: 'app-calendar-feed-settings',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, SkeletonComponent],
  template: `
    <section id="calendar" class="lo-panel" aria-labelledby="calendar-feed-title">
      <div class="feed-head">
        <div class="lo-page-title">
          <h2 id="calendar-feed-title">Adresse .ics (pour un autre calendrier)</h2>
          <p class="lo-muted">{{ summary() }}</p>
        </div>
        <button mat-icon-button type="button" (click)="expanded.set(!expanded())" [attr.aria-expanded]="expanded()"
          aria-controls="calendar-feed-body" [attr.aria-label]="expanded() ? 'Replier l’adresse .ics' : 'Déplier l’adresse .ics'">
          <mat-icon [svgIcon]="expanded() ? 'keyboard_arrow_up' : 'keyboard_arrow_down'" /></button>
      </div>
      @if (expanded()) {
      <div id="calendar-feed-body" class="feed-body">
      <p class="lo-muted">Abonne un calendrier (Google, l’iPhone, un deuxième Outlook) à cette adresse pour voir les repas, les
        séances et les tâches à heure fixe du foyer à côté de tes autres rendez-vous. Lecture seule : on modifie dans LifeOS.</p>
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if (!loaded()) {
        <app-skeleton [rows]="1" />
      } @else if (!apiUrl) {
        <p class="lo-muted">Adresse de l’API non configurée.</p>
      } @else if (feed(); as current) {
        <div class="feed-url">
          <code>{{ url() }}</code>
          <button mat-flat-button type="button" (click)="copy()">
            <mat-icon [svgIcon]="copied() ? 'check' : 'content_copy'" />{{ copied() ? 'Copiée' : 'Copier' }}</button>
        </div>
        <p class="lo-muted lo-small">{{ lastRead() }}</p>
        <div class="lo-actions">
          <button mat-stroked-button type="button" [disabled]="busy()" (click)="renew()"><mat-icon svgIcon="autorenew" />Régénérer l’adresse</button>
          <button mat-button type="button" class="danger" [disabled]="busy()" (click)="disable(current)"><mat-icon svgIcon="link_off" />Désactiver</button>
        </div>
        <p class="lo-muted lo-small">Régénérer coupe l’ancienne adresse : il faudra te réabonner partout. Garde-la pour toi, elle donne à lire les
          repas, les séances et les tâches du foyer.</p>
        <h3>Ce qui est envoyé</h3>
        <ul>
          <li>Les repas acceptés, avec tous leurs éléments ; les recettes avec leurs ingrédients et leur préparation.</li>
          <li>Les séances prévues, « ✓ » une fois faites, avec les exercices des routines.</li>
          <li>Les tâches qui ont une heure ; « Occupé » seulement quand elles sont privées.</li>
          <li>Pas les propositions en attente, ni les repas « Rien à prévoir ».</li>
          <li>Les 4 semaines passées et tout ce qui est prévu ensuite.</li>
        </ul>
        <h3>S’abonner dans Outlook</h3>
        <ol>
          <li>Ajouter un calendrier, puis « S’abonner à partir du web ».</li>
          <li>Coller l’adresse, nommer le calendrier « LifeOS » et choisir une couleur.</li>
        </ol>
        <p class="lo-muted lo-small with-icon"><mat-icon svgIcon="schedule" aria-hidden="true" />Outlook relit l’adresse quand il veut, en général
          toutes les quelques heures : un changement fait dans LifeOS n’y apparaît pas tout de suite.</p>
      } @else {
        <div class="lo-actions">
          <button mat-flat-button type="button" [disabled]="busy()" (click)="renew()"><mat-icon svgIcon="calendar_month" />Créer l’adresse</button>
        </div>
      }
      </div>
      }
    </section>
  `,
  styles: [`
    .lo-panel h2 { margin: 0; font: var(--mat-sys-title-medium); font-weight: 600; }
    .feed-head { display: flex; align-items: flex-start; justify-content: space-between; gap: 12px; }
    .feed-body { display: flex; flex-direction: column; gap: 12px; }
    h3 { margin: 8px 0 0; font: var(--mat-sys-title-small); }
    ul, ol { margin: 0; padding-left: 20px; display: flex; flex-direction: column; gap: 4px; }
    .feed-url { display: flex; flex-wrap: wrap; align-items: center; gap: 12px; }
    .feed-url code { padding: 6px 10px; border-radius: 8px; background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); overflow-wrap: anywhere; }
    .danger { color: var(--mat-sys-error); }
    .with-icon { display: flex; gap: 6px; align-items: flex-start; }
    .with-icon mat-icon { flex: 0 0 auto; width: 18px; height: 18px; }
  `],
})
export class CalendarFeedSettingsComponent implements OnInit {
  private readonly api = inject(LifeosApiService)
  private readonly confirm = inject(ConfirmService)
  private readonly settingsSummary = inject(SettingsSummaryService, { optional: true })
  readonly apiUrl = apiBaseUrl
  readonly feed = signal<CalendarFeedDto | null>(null)
  readonly loaded = signal(false)
  readonly busy = signal(false)
  readonly error = signal('')
  readonly copied = signal(false)
  /** Folded by default (ADR 0038): the Outlook.com sync comes first, the address serves other calendars. */
  readonly expanded = signal(false)
  readonly summary = computed(() => {
    if (!this.loaded()) return ''
    const feed = this.feed()
    if (!feed) return 'Inactive.'
    return feed.lastReadAt
      ? `Active · lue par un calendrier le ${new Date(feed.lastReadAt).toLocaleString('fr-FR', { day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' })}.`
      : 'Active · aucun calendrier ne l’a encore lue.'
  })
  readonly url = computed(() => { const feed = this.feed(); return feed && this.apiUrl ? calendarFeedUrl(this.apiUrl, feed.token) : '' })
  readonly lastRead = computed(() => {
    const read = this.feed()?.lastReadAt
    return read
      ? `Dernière lecture par un calendrier : ${new Date(read).toLocaleString('fr-FR', { day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit' })}.`
      : 'Aucun calendrier ne l’a encore lue.'
  })

  ngOnInit(): void { void this.load() }

  async load(): Promise<void> {
    if (!this.apiUrl) { this.loaded.set(true); return }
    try {
      this.feed.set((await firstValueFrom(this.api.get<CalendarFeedDto[]>(feeds)))[0] ?? null)
    } catch (error) {
      this.error.set(apiErrorMessage(error))
    } finally {
      this.loaded.set(true)
    }
  }

  async renew(): Promise<void> {
    if (this.feed() && !await this.confirm.ask({
      message: 'Régénérer l’adresse ? L’ancienne cessera de marcher : il faudra te réabonner dans chaque calendrier.', confirmLabel: 'Régénérer',
    })) return
    await this.run(async () => this.feed.set(await firstValueFrom(this.api.post<CalendarFeedDto>(feeds, {}))))
  }

  async disable(feed: CalendarFeedDto): Promise<void> {
    if (!await this.confirm.ask({
      message: 'Désactiver le calendrier ? Les calendriers abonnés ne recevront plus rien.', confirmLabel: 'Désactiver', danger: true,
    })) return
    await this.run(async () => {
      await firstValueFrom(this.api.delete(`${feeds}/${encodeURIComponent(feed.id)}`))
      this.feed.set(null)
    })
  }

  async copy(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.url())
      this.copied.set(true)
      setTimeout(() => this.copied.set(false), 2000)
    } catch {
      this.error.set('Copie impossible : sélectionne l’adresse à la main.')
    }
  }

  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true)
    this.error.set('')
    try {
      await action()
      this.settingsSummary?.update({ feedActive: this.feed() !== null })
    } catch (error) { this.error.set(apiErrorMessage(error)) } finally { this.busy.set(false) }
  }
}
