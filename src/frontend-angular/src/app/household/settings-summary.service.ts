import { inject, Injectable, signal } from '@angular/core'
import { firstValueFrom } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import type { AssistantConnectionDto, MemberProfileDto } from '@/app/core/api/api.models'
import { apiBaseUrl } from '@/environments/environment'
import { calendarFeeds, type CalendarFeedDto } from './calendar-feed-rules'
import { outlookConnection, type OutlookConnectionDto } from './outlook-sync-rules'
import type { ReminderSettings } from './reminder-rules'
import type { SettingsFacts } from './settings-groups'

type LoadedFacts = Omit<SettingsFacts, 'tipsEnabled' | 'email' | 'disabledUsages'>

/**
 * What the summary of Paramètres shows of each group, read through the groups' own endpoints. Provided by the settings page, so
 * a group page calls `refresh()` after a change and the summary beside it (computer) or above it (phone) follows.
 */
@Injectable()
export class SettingsSummaryService {
  private readonly api = inject(LifeosApiService)
  readonly facts = signal<LoadedFacts>({ profiles: null, reminders: null, outlook: null, feedActive: null, assistants: null })

  async refresh(): Promise<void> {
    const [profiles, reminders, outlook, feeds, assistants] = await Promise.allSettled([
      firstValueFrom(this.api.get<{ memberProfiles: MemberProfileDto[] }>('/households/members')),
      firstValueFrom(this.api.get<ReminderSettings>('/reminders/settings')),
      firstValueFrom(this.api.get<OutlookConnectionDto>(outlookConnection)),
      apiBaseUrl ? firstValueFrom(this.api.get<CalendarFeedDto[]>(calendarFeeds)) : Promise.reject(new Error('no API')),
      firstValueFrom(this.api.get<AssistantConnectionDto[]>('/account/connections')),
    ])
    const value = <T>(result: PromiseSettledResult<T>): T | null => result.status === 'fulfilled' ? result.value : null
    this.facts.set({
      profiles: value(profiles)?.memberProfiles ?? null,
      reminders: value(reminders),
      outlook: value(outlook),
      feedActive: feeds.status === 'fulfilled' ? feeds.value.length > 0 : null,
      assistants: value(assistants),
    })
  }

  /** A group page that already holds the new state passes it on, without a request. */
  update(patch: Partial<LoadedFacts>): void {
    this.facts.update(facts => ({ ...facts, ...patch }))
  }
}
