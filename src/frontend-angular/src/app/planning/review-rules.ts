import type { ReviewDto, ReviewSleepDto } from './planning.models'

/** A card of the week's review (ADR 0046): a big figure, its lines and the comparison with the week before. */
export interface ReviewCard {
  id: 'sport' | 'sleep' | 'meals' | 'tasks'
  icon: string
  title: string
  big: string
  unit: string
  lines: { label: string, value: string }[]
  note: string
}

const number = new Intl.NumberFormat('fr-FR', { maximumFractionDigits: 1 })
const plural = (count: number, one: string, many = `${one}s`) => `${count} ${count > 1 ? many : one}`

export function duration(minutes: number): string {
  return minutes < 60 ? `${minutes} min` : `${Math.floor(minutes / 60)} h ${String(minutes % 60).padStart(2, '0')}`
}

const sleepDuration = (seconds: number) => duration(Math.round(seconds / 60))

const kilometres = (km: number) => (km > 0 ? `${number.format(km)} km` : '')

const dayName = new Intl.DateTimeFormat('fr-FR', { weekday: 'long', timeZone: 'UTC' })

function previousSleep(sleep: ReviewSleepDto): string {
  if (sleep.previousAverageSeconds === null) return ''
  const score = sleep.previousAverageScore === null ? '' : `, score ${sleep.previousAverageScore}`
  return `Semaine d’avant : ${sleepDuration(sleep.previousAverageSeconds)}${score}`
}

/** The cards of the usages that are on, in the page's order; a missing value is said or left out, never counted as zero. */
export function reviewCards(review: ReviewDto): ReviewCard[] {
  const cards: ReviewCard[] = []
  const { sport, sleep, meals, tasks } = review
  if (sport) {
    const lines = sport.bySport.map(line => ({
      label: line.label,
      value: [String(line.sessions), kilometres(line.distanceKm) || duration(line.minutes)].join(' · '),
    }))
    if (sport.planned) lines.push({ label: 'Prévues faites', value: `${sport.plannedDone} sur ${sport.planned}` })
    if (review.current && sport.upcoming) lines.push({ label: 'Encore à faire', value: String(sport.upcoming) })
    cards.push({
      id: 'sport', icon: 'exercise', title: 'Sport', big: plural(sport.sessions, 'séance'),
      unit: [duration(sport.minutes), kilometres(sport.distanceKm)].filter(Boolean).join(' · '), lines,
      note: `Semaine d’avant : ${plural(sport.previousSessions, 'séance')}, ${duration(sport.previousMinutes)}`,
    })
  }
  if (sleep) {
    const lines: ReviewCard['lines'] = []
    if (sleep.shortestSeconds !== null && sleep.shortestDate && sleep.nights > 1) {
      lines.push({ label: 'Nuit la plus courte', value: `${sleepDuration(sleep.shortestSeconds)} (${dayName.format(new Date(sleep.shortestDate))})` })
    }
    if (sleep.restingHeartRate !== null) lines.push({ label: 'Cœur au repos', value: `${sleep.restingHeartRate} bpm` })
    if (sleep.hrv !== null) lines.push({ label: 'Variabilité (VFC)', value: `${sleep.hrv} ms` })
    if (sleep.nights) lines.push({ label: 'Nuits enregistrées', value: String(sleep.nights) })
    cards.push({
      id: 'sleep', icon: 'bedtime', title: 'Sommeil',
      big: sleep.averageSeconds === null ? 'Aucune nuit' : sleepDuration(sleep.averageSeconds),
      unit: sleep.averageSeconds === null ? 'enregistrée' : ['par nuit', sleep.averageScore === null ? '' : `score ${sleep.averageScore}`].filter(Boolean).join(' · '),
      lines, note: previousSleep(sleep),
    })
  }
  if (meals) {
    cards.push({
      id: 'meals', icon: 'restaurant', title: 'Repas', big: `${meals.planned} repas`, unit: 'prévus',
      lines: meals.planned ? [{ label: 'Cochés « Mangé »', value: `${meals.eaten} sur ${meals.planned}` }] : [],
      note: meals.eaten < meals.planned ? 'Un repas non coché n’est pas forcément sauté' : '',
    })
  }
  if (tasks) {
    const lines = [{ label: 'Routines faites', value: String(tasks.routines) }]
    if (tasks.late !== null) lines.push({ label: 'En retard', value: tasks.late ? plural(tasks.late, 'todo') : 'aucun' })
    cards.push({
      id: 'tasks', icon: 'check_circle', title: 'Tâches', big: plural(tasks.todos, 'todo'), unit: tasks.todos > 1 ? 'faits' : 'fait', lines,
      note: `Semaine d’avant : ${plural(tasks.previousTodos, 'todo')}, ${plural(tasks.previousRoutines, 'routine')}`,
    })
  }
  return cards
}

export function noteHint(current: boolean): string {
  return current ? 'À écrire avant dimanche matin pour que Claude en tienne compte.' : 'Claude peut le relire avant sa prochaine proposition.'
}
