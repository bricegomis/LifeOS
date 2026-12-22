import { effect, inject, signal, untracked } from '@angular/core'
import { followMonth } from '@/app/core/navigation/day-rules'
import { DayService } from '@/app/core/navigation/day.service'
import { parisToday } from '@/app/core/paris-day'

/** The month shown by the Budget pages, kept while moving between them. */
const SELECTED_MONTH = signal(parisToday().slice(0, 7))
let asOf = parisToday()

/** The selected month, for a page's field: left on the current month, it follows it when the month turns. */
export function selectedMonth(): typeof SELECTED_MONTH {
  const day = inject(DayService)
  const follow = (today: string): void => { SELECTED_MONTH.update(month => followMonth(month, asOf, today)); asOf = today }
  follow(untracked(day.today))
  effect(() => { const today = day.today(); untracked(() => follow(today)) })
  return SELECTED_MONTH
}
