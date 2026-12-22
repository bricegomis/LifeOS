import type { ActivityStandingDto, RunningDistanceCode, RunningDistanceDto, RunningSpike, RunningStandingDto, RunningStopReason, RunningWeek, Vo2MaxPosition } from './sports.models.ts'
import { dayMonth, decimal, duration, longDay, monthYear } from './sport-format.ts'

/** « Où j'en suis » (ADR 0045): the texts and the drawings, from what the API computed. */

export const DISTANCE_LABELS: Record<RunningDistanceCode, string> = {
  '5k': '5 km', '10k': '10 km', '15k': '15 km', 'half': 'Semi, 21,1 km', 'marathon': 'Marathon',
}
export const STOP_REASONS: { code: RunningStopReason, label: string }[] = [
  { code: 'injury', label: 'Blessure' }, { code: 'illness', label: 'Maladie' }, { code: 'holiday', label: 'Vacances' }, { code: 'other', label: 'Autre' },
]
/** How often the longest run grows by 10 %. */
export const PACES: { days: number, label: string }[] = [
  { days: 7, label: 'Chaque semaine' }, { days: 14, label: 'Toutes les 2 semaines' }, { days: 21, label: 'Toutes les 3 semaines' },
]

const plural = (count: number, word: string) => `${count} ${word}${count > 1 ? 's' : ''}`
const monthOf = (iso: string) => monthYear(iso).split(' ')[0]!
const yearOf = (iso: string) => iso.slice(0, 4)

export function addDays(iso: string, days: number): string {
  const date = new Date(`${iso}T12:00:00Z`)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}
/** "le 14 octobre 2025" without the weekday. */
export function fullDay(iso: string): string { return `${Number(iso.slice(8))} ${monthYear(iso)}` }

export function stepLabel(days: number, short = false): string {
  if (days >= 365) return '1 an'
  return `${days / 7} ${short ? 'sem.' : 'semaines'}`
}

/** One bar per step: full once the current stretch covers it, the next one in progress, the others empty. */
export function stepBars(running: Pick<RunningStandingDto, 'current' | 'steps'>): { days: number, label: string, sub: string, percent: number }[] {
  const days = running.current?.days ?? 0
  const next = running.current ? running.steps.find(step => step.days > days)?.days : undefined
  return running.steps.map(step => ({
    days: step.days,
    label: stepLabel(step.days, true),
    sub: step.reached ? 'déjà atteint' : 'jamais',
    percent: running.current && step.days <= days ? 100 : step.days === next ? Math.floor(days * 100 / step.days) : 0,
  }))
}

function stepDate(iso: string, today: string): string {
  return yearOf(iso) === yearOf(today) ? longDay(iso).toLocaleLowerCase('fr') : `le ${fullDay(iso)}`
}

/** The next step of the current stretch, then the first one never reached when it is another. */
export function stepGoals(running: Pick<RunningStandingDto, 'steps'>, today: string): { lead: string, text: string }[] {
  const next = running.steps.find(step => step.expectedOn)
  if (!next) return []
  const goals = [{ lead: 'Prochain palier', text: `${stepLabel(next.days)}, ${stepDate(next.expectedOn!, today)}` }]
  const never = running.steps.find(step => step.expectedOn && !step.reached)
  if (never && never !== next) goals.push({ lead: 'Jamais atteint', text: `${stepLabel(never.days)}, ${stepDate(never.expectedOn!, today)}` })
  return goals
}

export function recordLine(running: Pick<RunningStandingDto, 'current' | 'record'>): string {
  const { current, record } = running
  if (!record) return ''
  if (current && current.from === record.from) return 'C’est ton record.'
  const span = yearOf(record.from) === yearOf(record.to)
    ? monthOf(record.from) === monthOf(record.to) ? monthYear(record.to) : `${monthOf(record.from)} à ${monthYear(record.to)}`
    : `${monthYear(record.from)} à ${monthYear(record.to)}`
  const length = record.days >= 14 ? `${Math.floor(record.days / 7)} semaines` : plural(record.days, 'jour')
  return `Ton record est de ${length} (${span}).`
}

export interface DistanceRow { code: RunningDistanceCode, name: string, mine: string, state: 'done' | 'next' | 'later', french: number | null }

export function distanceRows(running: Pick<RunningStandingDto, 'distances' | 'longestKm'>): DistanceRow[] {
  const next = running.distances.find(distance => distance.runs === 0)
  const longest = running.longestKm ? ` ; ta plus longue : ${decimal(running.longestKm)} km` : ''
  return running.distances.map(distance => ({
    code: distance.code,
    name: DISTANCE_LABELS[distance.code],
    mine: distance.runs > 0 ? `${plural(distance.runs, 'sortie')}, la première le ${fullDay(distance.firstOn!)}`
      : distance === next ? `Ton prochain palier${longest}` : 'Pas encore',
    state: distance.runs > 0 ? 'done' : distance === next ? 'next' : 'later',
    french: distance.french?.percent ?? null,
  }))
}

/** "58, 42, 18 et 7 %" in the order of the ladder. */
export function shares(distances: RunningDistanceDto[], who: 'men' | 'women'): string {
  const values = distances.flatMap(distance => distance.french ? [String(distance.french[who])] : [])
  return `${values.slice(0, -1).join(', ')} et ${values.at(-1)} %`
}

export function regularityLine(running: Pick<RunningStandingDto, 'weeks' | 'weeksRun' | 'weeksCounted' | 'weeklyRunnersPercent'>): string {
  const french = `${running.weeklyRunnersPercent} % des Français courent au moins une fois par semaine.`
  const first = running.weeks.at(-1 - running.weeksCounted)
  if (!running.weeksCounted || !first) return french
  return `${french} Toi, ${plural(running.weeksRun, 'semaine')} sur ${running.weeksCounted} depuis ${monthYear(first.monday)}.`
}

/** When the longest run would reach each distance, growing by 10 % every `paceDays`; null once already within reach. */
export function projection(baseKm: number, paceDays: number, today: string): { name: string, when: string | null }[] {
  return [{ name: '10 km', km: 10 }, { name: '15 km', km: 15 }, { name: 'Semi', km: 21.1 }].map(({ name, km }) => {
    if (baseKm >= km) return { name, when: null }
    const steps = Math.ceil(Math.log(km / baseKm) / Math.log(1.1) - 1e-9)
    return { name, when: monthYear(addDays(today, steps * paceDays)) }
  })
}

/** Weeks to draw: at most `count`, never before the first run. */
export function drawnWeeks(running: Pick<RunningStandingDto, 'weeks' | 'weeksCounted'>, count: number): RunningWeek[] {
  return running.weeks.slice(-Math.min(count, running.weeksCounted + 1))
}
export function runningBars(weeks: RunningWeek[]): { monday: string, title: string, percent: number, empty: boolean }[] {
  const max = Math.max(1, ...weeks.map(week => week.km))
  return weeks.map((week, index) => ({
    monday: week.monday,
    title: `Semaine du ${fullDay(week.monday)} : ${week.km ? `${decimal(week.km)} km` : week.runs ? plural(week.runs, 'sortie') : 'pas de course'}`,
    percent: week.km ? Math.max(2, Math.round(week.km * 100 / max)) : 0,
    // The current week is not over: never shown as a week without running.
    empty: week.runs === 0 && index < weeks.length - 1,
  }))
}

export function spikeLine(spike: RunningSpike | null, lastRunOn: string): string {
  if (!spike) return 'Pas de sortie inhabituelle juste avant'
  const days = Math.round((Date.parse(lastRunOn) - Date.parse(spike.date)) / 86_400_000)
  const when = days === 0 ? 'Le dernier jour' : days < 6 ? `${plural(days, 'jour')} avant` : days < 11 ? 'Une semaine avant' : days < 18 ? 'Deux semaines avant' : 'Trois semaines avant'
  return `${when} : ${decimal(spike.distanceKm)} km, soit ${spike.percent} % de plus que d’habitude`
}

/** What the stops have in common, said as a hint and never as a cause. */
export function stopsLine(running: Pick<RunningStandingDto, 'stops' | 'spikeCount'>): string {
  const total = running.stops.length
  const linked = running.stops.filter(stop => stop.spike).length
  if (!total) return ''
  const ask = running.stops.some(stop => !stop.reason) ? ' Note la raison de chaque arrêt pour y voir clair.' : ''
  if (!linked) return `Aucune sortie nettement plus longue que d’habitude dans les trois semaines avant ${total > 1 ? 'tes arrêts' : 'ton arrêt'}.${ask}`
  const verb = linked > 1 ? 'suivent' : 'suit'
  const rest = running.spikeCount > linked
    ? ` Mais il y a eu ${running.spikeCount} sorties de ce genre en tout : c’est un indice, pas une preuve.` : ' C’est un indice, pas une preuve.'
  return `${linked} de tes ${total} arrêts ${verb}, à moins de trois semaines, une sortie nettement plus longue que d’habitude.${rest}${ask}`
}

/** "top 10 %" above the median, else the share of people below; steps of 5 %, as fine as a watch estimate allows. */
export function vo2Rank(position: Pick<Vo2MaxPosition, 'percentile'>): string {
  if (position.percentile >= 50) return `top ${Math.max(5, Math.ceil((100 - position.percentile) / 5) * 5)} %`
  return `mieux que ${Math.floor(position.percentile / 5) * 5} %`
}
export function vo2Band(position: Pick<Vo2MaxPosition, 'sex' | 'ageFrom' | 'ageTo'>): string {
  return `${position.sex === 'homme' ? 'Hommes' : 'Femmes'} de ${position.ageFrom} à ${position.ageTo - 1} ans`
}

export function activityBars(activity: Pick<ActivityStandingDto, 'weeks' | 'weeklyMinutes'>, walking: boolean):
  { bars: { monday: string, title: string, percent: number, reached: boolean }[], line: number } {
  const minutes = activity.weeks.map(week => walking ? week.minutes : week.minutes - week.walkingMinutes)
  const top = Math.max(activity.weeklyMinutes * 1.2, ...minutes)
  return {
    bars: activity.weeks.map((week, index) => ({
      monday: week.monday,
      title: `Semaine du ${dayMonth(week.monday)} : ${duration(minutes[index]!)}`,
      percent: Math.round(minutes[index]! * 100 / top),
      reached: minutes[index]! >= activity.weeklyMinutes,
    })),
    line: Math.round(activity.weeklyMinutes * 1000 / top) / 10,
  }
}
