const day = new Intl.DateTimeFormat('fr-CA', { timeZone: 'Europe/Paris' })

/** Today in Paris (yyyy-MM-dd), the API's day, whatever the device's time zone. The only way to ask for today's date. */
export function parisToday(now = new Date()): string { return day.format(now) }

const clock = new Intl.DateTimeFormat('fr-FR', { timeZone: 'Europe/Paris', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })

/** The time in Paris, « HH:MM ». */
export function parisClock(now = new Date()): string { return clock.format(now) }

const title = new Intl.DateTimeFormat('fr-FR', { timeZone: 'UTC', weekday: 'long', day: 'numeric', month: 'long' })

/** « Mercredi 23 décembre » for a day `yyyy-MM-dd`. */
export function dayTitle(iso: string): string {
  const text = title.format(new Date(`${iso}T12:00:00Z`))
  return text.charAt(0).toUpperCase() + text.slice(1)
}
