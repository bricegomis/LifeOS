/** The household's calendar feed as the API gives it (ADR 0037). */
export interface CalendarFeedDto { id: string, token: string, createdAt: string, lastReadAt: string | null }

export const calendarFeeds = '/planning/calendar-feeds'

/** The address a calendar subscribes to: the API's base URL (no `/api`), the feed route and the secret token. */
export function calendarFeedUrl(base: string, token: string): string {
  return `${base.replace(/\/+$/, '')}/api${calendarFeeds}/${encodeURIComponent(token)}.ics`
}
