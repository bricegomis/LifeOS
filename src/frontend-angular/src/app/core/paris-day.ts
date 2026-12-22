const day = new Intl.DateTimeFormat('fr-CA', { timeZone: 'Europe/Paris' })

/** Today in Paris (yyyy-MM-dd), the API's day, whatever the device's time zone. The only way to ask for today's date. */
export function parisToday(now = new Date()): string { return day.format(now) }
