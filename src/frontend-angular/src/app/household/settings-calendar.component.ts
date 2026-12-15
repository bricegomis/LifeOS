import { Component } from '@angular/core'
import { CalendarFeedSettingsComponent } from './calendar-feed-settings.component'
import { OutlookSyncSettingsComponent } from './outlook-sync-settings.component'

/** Paramètres › Calendrier: the Semainier written to Outlook.com (ADR 0038), then the .ics address for another calendar (ADR 0037). */
@Component({
  selector: 'app-settings-calendar',
  standalone: true,
  imports: [OutlookSyncSettingsComponent, CalendarFeedSettingsComponent],
  template: `
    <app-outlook-sync-settings />
    <app-calendar-feed-settings />
  `,
  styles: [`:host { display: flex; flex-direction: column; gap: 16px; }`],
})
export class SettingsCalendarComponent {}
