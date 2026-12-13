import { hourLabel, momentAt, type TodayItem, type TodaySectionKey } from './today-items.ts'

export { momentAt }

type Moment = Exclude<TodaySectionKey, 'late' | 'validate'>

export const MOMENT_GREETING: Record<Moment, string> = {
  matin: 'Bonjour', midi: 'Bon appétit', journee: 'Bon après-midi', soir: 'Bonsoir',
}

/** Sections shown by « Maintenant »: the sessions to validate, what is late, then the current moment, then what remains of the day. */
export function nowSections(moment: Moment): TodaySectionKey[] {
  const order: Moment[] = ['matin', 'midi', 'journee', 'soir']
  return ['validate', 'late', ...order.slice(order.indexOf(moment))]
}

export interface NowTiles {
  /** The sport routine to start or continue now: the one of this moment first, else any planned one. */
  routine: TodayItem | null
  /** The first challenge not reached today. */
  challenge: TodayItem | null
  /** Supplements of this moment: how many are left of how many. */
  supplements: { left: number, total: number }
  /** The meal of now, else the next one not eaten today (ADR 0035), and the one after it (« Ensuite »). */
  meal: { item: TodayItem, when: string, next: string | null } | null
  /** The sport session of now, else the next one of today still to do (ADR 0036). */
  session: { item: TodayItem, when: string } | null
}

/** « Maintenant, jusqu'à 13 h » or « À 12 h 30 ». */
function whenLabel(item: TodayItem, time: string): string {
  return (item.start ?? '') <= time ? `Maintenant, jusqu’à ${hourLabel(item.end ?? '')}` : `À ${hourLabel(item.start ?? '')}`
}

/** The big tiles of « Maintenant », from the home page's items; `time` is the Paris time « HH:MM ». */
export function nowTiles(items: TodayItem[], moment: Moment, time = '00:00'): NowTiles {
  const routines = items.filter(item => item.kind === 'sport-routine' && !item.done)
  const supplements = items.filter(item => item.kind === 'supplement' && item.section === moment)
  const upcoming = (kind: TodayItem['kind']) => items.filter(item => item.kind === kind && !item.done && item.section !== 'validate' && (item.end ?? '') > time)
    .sort((a, b) => (a.start ?? '').localeCompare(b.start ?? ''))
  const meals = upcoming('meal')
  const sessions = upcoming('session')
  return {
    routine: routines.find(item => item.section === moment) ?? routines[0] ?? null,
    challenge: items.find(item => item.kind === 'challenge' && !item.done) ?? null,
    supplements: { left: supplements.filter(item => !item.done).length, total: supplements.length },
    meal: meals[0] ? {
      item: meals[0],
      when: whenLabel(meals[0], time),
      next: meals[1] ? `Ensuite à ${hourLabel(meals[1].start ?? '')} : ${meals[1].title}` : null,
    } : null,
    session: sessions[0] ? { item: sessions[0], when: whenLabel(sessions[0], time) } : null,
  }
}
