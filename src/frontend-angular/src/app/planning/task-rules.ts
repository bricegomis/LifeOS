import type { PlannedMealDto, PlannedSessionDto, PlannedTaskDto } from './planning.models'
import { clock, DAY_END, DAY_START, minutesOf, STEP, timeOf } from './planner-rules.ts'
import { durationText, type RemindChoice } from './session-rules.ts'

/** Todos and household routines of the Semainier (ADR 0050): where a block sits, the hours drawn, what overlaps, and the task window. */

const MIDNIGHT = 24 * 60
/** Height, in minutes, of a task without a duration; the duration itself stays unknown. */
export const UNKNOWN_DURATION = 30

export const isLateTask = (task: PlannedTaskDto): boolean => task.state === 'late'
/** Only an open todo moves: a routine's day and time are those of every time, changed on its own page. */
export const isMovable = (task: PlannedTaskDto): boolean => task.kind === 'todo' && task.state !== 'done'
/** A done routine is unticked by removing its pass. */
export const canTick = (task: PlannedTaskDto): boolean => task.canTick || task.state === 'done'
/** A routine has one entry a day, so its id alone names no block. */
export const taskKey = (task: PlannedTaskDto): string => `${task.kind}-${task.id}-${task.date}`

/** Where a task with a time is drawn, cut at midnight. */
export function taskSlot(task: PlannedTaskDto): { start: number, duration: number } {
  const start = minutesOf(task.at!)
  return { start, duration: Math.min(task.durationMinutes ?? UNKNOWN_DURATION, MIDNIGHT - start) }
}

/** « 15:00 – 16:15 », « 15:00 · durée inconnue », « 23:30 – 0:30 (+1 j) ». */
export function taskRange(task: PlannedTaskDto): string {
  const start = minutesOf(task.at!)
  if (task.durationMinutes === null) return `${clock(start)} · durée inconnue`
  const end = start + task.durationMinutes
  return `${clock(start)} – ${clock(end % MIDNIGHT)}${end > MIDNIGHT ? ' (+1 j)' : ''}`
}

/** « En retard · Routine · Privé », the last line of a block; the duration of a task of the strip. */
export function taskMeta(task: PlannedTaskDto): string {
  return [
    isLateTask(task) ? 'En retard' : task.state === 'done' ? 'Faite' : '', task.kind === 'routine' ? 'Routine' : '',
    !task.at && task.durationMinutes ? durationText(task.durationMinutes) : '',
  ].filter(Boolean).join(' · ')
}

/** The hours drawn: 6:00 to 21:00, more only when a block asks for it, by whole hours and until midnight. */
export function gridSpan(blocks: { start: number, duration: number }[]): { from: number, to: number } {
  return {
    from: Math.min(DAY_START, ...blocks.map(b => Math.floor(b.start / 60) * 60)),
    to: Math.min(MIDNIGHT, Math.max(DAY_END, ...blocks.map(b => Math.ceil((b.start + b.duration) / 60) * 60))),
  }
}

// Overlaps

/** Something that takes the main profile's time; without a duration only its start counts. */
export interface Busy { key: string, kind: 'meal' | 'session' | 'task', label: string, start: number, duration: number | null }

export function overlaps(a: Busy, b: Busy): boolean {
  if (a.duration === null && b.duration === null) return a.start === b.start
  if (a.duration === null) return a.start >= b.start && a.start < b.start + b.duration!
  if (b.duration === null) return b.start >= a.start && b.start < a.start + a.duration
  return a.start < b.start + b.duration && b.start < a.start + a.duration
}

/** What still takes time on a day: not what is done, late, skipped or « Rien à prévoir ». */
export function busyTasks(tasks: PlannedTaskDto[], date: string): Busy[] {
  return tasks.filter(t => t.date === date && t.at && t.main && t.state === 'open')
    .map(t => ({ key: `task:${taskKey(t)}`, kind: 'task', label: `« ${t.title} »`, start: minutesOf(t.at!), duration: t.durationMinutes }))
}
export function busyMeals(meals: PlannedMealDto[], date: string, title: (meal: PlannedMealDto) => string): Busy[] {
  return meals.filter(m => m.date === date && !m.nothing && !m.skipped)
    .map(m => ({ key: `meal:${m.id}`, kind: 'meal', label: `le repas « ${title(m)} »`, start: minutesOf(m.start), duration: m.durationMinutes }))
}
export function busySessions(sessions: PlannedSessionDto[], date: string, title: (session: PlannedSessionDto) => string): Busy[] {
  return sessions.filter(s => s.date === date && (s.state === 'planned' || s.state === 'pending'))
    .map(s => ({ key: `session:${s.id}`, kind: 'session', label: `la séance « ${title(s)} »`, start: minutesOf(s.start), duration: s.durationMinutes }))
}

/**
 * What each block of a day overlaps, by block key. A meal and a session are left out: the API already tells it (ADR 0036),
 * as two meals, which the plan never holds at one moment.
 */
export function overlapsOfDay(day: Busy[]): Map<string, Busy[]> {
  const result = new Map<string, Busy[]>()
  for (const a of day) {
    const found = day.filter(b => b.key !== a.key && (a.kind === 'task' || b.kind === 'task' || (a.kind === 'session' && b.kind === 'session')) && overlaps(a, b))
    if (found.length) result.set(a.key, found)
  }
  return result
}

/** « le repas « Dhal » (12:30–13:30) et « Laverie » (15:00) ». */
export function busyText(list: Busy[]): string {
  return list.map(b => `${b.label} (${clock(b.start)}${b.duration === null ? '' : `–${clock((b.start + b.duration) % MIDNIGHT)}`})`).join(' et ')
}

// The task window

export interface TaskDraft { title: string, timed: boolean, date: string, start: string, duration: number | null, remind: RemindChoice, isPrivate: boolean }

/** `suggested`: the time offered once « À une heure précise » is switched on. */
export function taskDraft(task: PlannedTaskDto | null, date: string, start: number | null, duration: number | null, suggested = 9 * 60): TaskDraft {
  const shown = timeOf(suggested).slice(0, 5)
  if (!task) return { title: '', timed: start !== null, date, start: start === null ? shown : timeOf(start).slice(0, 5), duration, remind: '0', isPrivate: false }
  return {
    title: task.title, timed: task.at !== null, date: task.date, start: task.at?.slice(0, 5) ?? shown, duration: task.durationMinutes,
    remind: task.at === null ? '0' : task.remindMinutesBefore === null ? 'none' : String(task.remindMinutesBefore) as RemindChoice, isPrivate: task.private,
  }
}

/** « Inconnue » and the usual durations, plus the task's own. */
export function taskDurations(current: number | null): { value: number | null, label: string }[] {
  const values = [5, 10, 15, 20, 30, 45, 60, 75, 90, 120, 180, 240]
  if (current !== null && !values.includes(current)) values.push(current)
  return [{ value: null, label: 'Inconnue' }, ...values.sort((a, b) => a - b).map(value => ({ value, label: durationText(value) }))]
}

/** The fields of a todo the Semainier changes; the others (notes, priority, project…) are kept from the todo itself. */
export interface TaskFields {
  title: string, dueOn: string, dueAt: string | null, durationMinutes: number | null, remindMinutesBefore: number | null, private: boolean
}

export function taskFields(draft: TaskDraft): TaskFields | string {
  const title = draft.title.trim()
  if (!title) return 'Donne un titre à la tâche.'
  if (!draft.date) return 'Choisis le jour.'
  if (draft.timed && !/^\d{2}:\d{2}$/.test(draft.start)) return 'Donne l’heure de début.'
  return {
    title, dueOn: draft.date, dueAt: draft.timed ? `${draft.start}:00` : null, durationMinutes: draft.duration,
    remindMinutesBefore: !draft.timed || draft.remind === 'none' ? null : Number(draft.remind), private: draft.isPrivate,
  }
}

/** « Dans Outlook : « Occupé » », what the household's calendars say of the task. */
export function calendarLine(draft: Pick<TaskDraft, 'title' | 'timed' | 'isPrivate'>): string {
  if (!draft.timed) return 'Sans heure, la tâche ne part pas dans Outlook.'
  return draft.isPrivate ? 'Dans Outlook : « Occupé », sans titre ni lien.' : `Dans Outlook : « ${draft.title.trim() || 'le titre de la tâche'} ».`
}

/** The next quarter hour, to offer when adding a task today. */
export function nextQuarter(minutes: number): number { return Math.min(MIDNIGHT - STEP, Math.ceil(minutes / STEP) * STEP) }
