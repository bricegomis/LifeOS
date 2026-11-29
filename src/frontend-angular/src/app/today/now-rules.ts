import type { TodayItem, TodaySectionKey } from './today-items.ts'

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
}

/** The big tiles of « Maintenant », from the home page's items. */
export function nowTiles(items: TodayItem[], moment: Exclude<TodaySectionKey, 'late'>): NowTiles {
  const routines = items.filter(item => item.kind === 'sport-routine' && !item.done)
  const supplements = items.filter(item => item.kind === 'supplement' && item.section === moment)
  return {
    routine: routines.find(item => item.section === moment) ?? routines[0] ?? null,
    challenge: items.find(item => item.kind === 'challenge' && !item.done) ?? null,
    supplements: { left: supplements.filter(item => !item.done).length, total: supplements.length },
  }
}
