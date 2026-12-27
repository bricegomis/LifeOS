import { DAY_END, DAY_START } from './planner-rules.ts'

/** Pixels per hour of the phone's day (ADR 0035): from the whole day on one screen to quarter hours of 40 px. */
export const PHONE_HOUR = 160
/** Below this an hour is too small for two lines: a block says its time and its title on one. */
export const COMPACT_HOUR = 80
const QUARTERS_HOUR = 110
const HOURS = (DAY_END - DAY_START) / 60

/** The hour that fits 6:00 to 21:00 in `height` pixels, the calendar's own margins (26 px) left out. */
export function fitHour(height: number): number {
  return Math.max(24, Math.min(PHONE_HOUR, Math.floor((height - 26) / HOURS)))
}

/** The hour after two fingers went from `from` to `to` pixels apart, between the whole day and the largest. */
export function pinchHour(hour: number, from: number, to: number, fit: number): number {
  return from > 0 ? Math.max(fit, Math.min(PHONE_HOUR, Math.round(hour * to / from))) : hour
}

/** Minutes between two lines of the phone's calendar: quarter hours only when they can be read. */
export function tickStep(hour: number): number { return hour >= QUARTERS_HOUR ? 15 : 60 }
