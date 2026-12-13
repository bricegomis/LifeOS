import { hourLabel, type TodayItem, type TodaySectionKey } from './today-items.ts'

/** Moment of the day at a Paris time « HH:MM » (ADR 0024): before 11 h matin, before 14 h midi, before 18 h the day, then soir. */
export function momentAt(time: string): Exclude<TodaySectionKey, 'late'> {
  if (time < '11:00') return 'matin'
  if (time < '14:00') return 'midi'
  if (time < '18:00') return 'journee'
  return 'soir'
}

export const MOMENT_GREETING: Record<Exclude<TodaySectionKey, 'late'>, string> = {
  matin: 'Bonjour', midi: 'Bon appétit', journee: 'Bon après-midi', soir: 'Bonsoir',
}

/** Sections shown by « Maintenant »: what is late, then the current moment, then what remains of the day. */
export function nowSections(moment: Exclude<TodaySectionKey, 'late'>): TodaySectionKey[] {
  const order: Exclude<TodaySectionKey, 'late'>[] = ['matin', 'midi', 'journee', 'soir']
  return ['late', ...order.slice(order.indexOf(moment))]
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
}

/** The big tiles of « Maintenant », from the home page's items; `time` is the Paris time « HH:MM ». */
export function nowTiles(items: TodayItem[], moment: Exclude<TodaySectionKey, 'late'>, time = '00:00'): NowTiles {
  const routines = items.filter(item => item.kind === 'sport-routine' && !item.done)
  const supplements = items.filter(item => item.kind === 'supplement' && item.section === moment)
  const meals = items.filter(item => item.kind === 'meal' && !item.done && (item.end ?? '') > time).sort((a, b) => (a.start ?? '').localeCompare(b.start ?? ''))
  return {
    routine: routines.find(item => item.section === moment) ?? routines[0] ?? null,
    challenge: items.find(item => item.kind === 'challenge' && !item.done) ?? null,
    supplements: { left: supplements.filter(item => !item.done).length, total: supplements.length },
    meal: meals[0] ? {
      item: meals[0],
      when: (meals[0].start ?? '') <= time ? `Maintenant, jusqu’à ${hourLabel(meals[0].end ?? '')}` : `À ${hourLabel(meals[0].start ?? '')}`,
      next: meals[1] ? `Ensuite à ${hourLabel(meals[1].start ?? '')} : ${meals[1].title}` : null,
    } : null,
  }
}
