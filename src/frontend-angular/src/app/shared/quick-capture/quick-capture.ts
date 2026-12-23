/** Quick capture (ADR 0023, ADR 0046), from every page: a note, a todo (title and when) or a symptom (type and intensity, now). */

export type CaptureKind = 'note' | 'todo' | 'symptom'

/** What can be noted, given the usages switched off (ADR 0044). */
export function captureKinds(off: ReadonlySet<string>): { kind: CaptureKind, label: string }[] {
  return ([
    { kind: 'note', label: 'Note', usage: 'notes' }, { kind: 'todo', label: 'Todo', usage: 'tasks' }, { kind: 'symptom', label: 'Symptôme', usage: 'health' },
  ] as const).filter(item => !off.has(item.usage)).map(({ kind, label }) => ({ kind, label }))
}

export interface QuickNoteRequest { id: string, title: string | null, content: string, inbox: true }

/** The note to create in « À trier », or the message to show. Its id is chosen here: sent twice, it is created once. */
export function quickNoteRequest(text: string, title: string, id: string): QuickNoteRequest | string {
  const content = text.trim()
  const name = title.trim()
  if (!content && !name) return 'Écris d’abord ta note.'
  if (name.length > 200) return 'Titre : 200 caractères au plus.'
  if (content.length > 200_000) return 'Une note fait 200 000 caractères au plus.'
  return { id, title: name || null, content, inbox: true }
}

export type QuickWhen = 'today' | 'tomorrow' | 'weekend' | 'none'

export const QUICK_WHENS: { value: QuickWhen, label: string }[] = [
  { value: 'today', label: 'Aujourd’hui' },
  { value: 'tomorrow', label: 'Demain' },
  { value: 'weekend', label: 'Ce week-end' },
  { value: 'none', label: 'Sans date' },
]

function addDays(iso: string, days: number): string {
  const date = new Date(`${iso}T12:00:00Z`)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}

/** Due day of a choice: « Ce week-end » is the coming Saturday, or today on a Saturday or a Sunday. */
export function quickDueOn(when: QuickWhen, today: string): string | null {
  if (when === 'none') return null
  if (when === 'today') return today
  if (when === 'tomorrow') return addDays(today, 1)
  const weekday = new Date(`${today}T12:00:00Z`).getUTCDay() // 0 Sunday … 6 Saturday
  return weekday === 0 || weekday === 6 ? today : addDays(today, 6 - weekday)
}

export interface QuickTodoRequest {
  title: string, notes: null, dueOn: string | null, durationMinutes: null, priority: 'normal', tags: string[], projectId: null
}

/** The todo to create, or the message to show. */
export function quickTodoRequest(title: string, when: QuickWhen, today: string): QuickTodoRequest | string {
  const text = title.trim()
  if (!text) return 'Écris d’abord le todo.'
  if (text.length > 200) return 'Titre : 200 caractères au plus.'
  return { title: text, notes: null, dueOn: quickDueOn(when, today), durationMinutes: null, priority: 'normal', tags: [], projectId: null }
}

/** « 09:41:00 »: the time of a symptom noted now, in Paris. */
export function parisTime(now: Date): string {
  const text = new Intl.DateTimeFormat('fr-FR', { timeZone: 'Europe/Paris', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(now)
  return `${text}:00`
}

/** Postponing a todo from the home page: tomorrow, next Monday, a week later, or no date. */
export function postponeOptions(today: string): { label: string, date: string | null }[] {
  const weekday = new Date(`${today}T12:00:00Z`).getUTCDay()
  const toMonday = ((8 - weekday) % 7) || 7
  return [
    { label: 'Demain', date: addDays(today, 1) },
    { label: 'Lundi prochain', date: addDays(today, toMonday) },
    { label: 'Dans une semaine', date: addDays(today, 7) },
    { label: 'Sans date', date: null },
  ]
}

export interface PostponedTodo {
  title: string, notes: string | null, durationMinutes: number | null, priority: string, tags: string[], projectId: string | null
  dueAt?: string | null, remindMinutesBefore?: number | null
}

/** The update that postpones a todo, keeping every other field (the API replaces the whole todo); its time needs a day. */
export function postponedTodo(todo: PostponedTodo, dueOn: string | null) {
  return {
    title: todo.title, notes: todo.notes, dueOn, durationMinutes: todo.durationMinutes, priority: todo.priority, tags: todo.tags, projectId: todo.projectId,
    dueAt: dueOn ? todo.dueAt ?? null : null, remindMinutesBefore: dueOn ? todo.remindMinutesBefore ?? null : null,
  }
}
