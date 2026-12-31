import { inject, Injectable } from '@angular/core'
import { map, type Observable, switchMap } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import type {
  FoodChoice, MealElementCostDto, MealElementInput, MealMoveRequest, MealProfile, MealProposalDto, PlannedMealDto, PlannedMealRequest, PlannedSessionDto, PlannedSessionRequest, PlannedTaskDto,
  PlannerRulesDto, PlannerSportWeekDto, RecipeChoice, ReviewDto, RoutineChoice, SportChoice, TemplateChoice, WorkdayDto, WorkdayRequest,
} from './planning.models'
import type { TaskFields } from './task-rules'

const id = (value: string) => encodeURIComponent(value)
const meals = '/planning/meals'
const sessions = '/planning/sessions'
const workdays = '/planning/workdays'
const todos = '/tasks/todos'

/**
 * Every HTTP call of the Semainier (ADR 0035, ADR 0036). Recipes and foods are read through the Food endpoints, sports, templates,
 * routines and Garmin through the Sport and account endpoints, tasks are written through the Tasks endpoints (ADR 0050), never their code.
 */
@Injectable({ providedIn: 'root' })
export class PlanningApiService {
  private readonly api = inject(LifeosApiService)

  meals(from: string, to: string): Observable<PlannedMealDto[]> { return this.api.get<PlannedMealDto[]>(meals, { from, to }) }
  create(request: PlannedMealRequest): Observable<PlannedMealDto> { return this.api.post<PlannedMealDto>(meals, request) }
  update(mealId: string, request: PlannedMealRequest): Observable<PlannedMealDto> { return this.api.put<PlannedMealDto>(`${meals}/${id(mealId)}`, request) }
  move(mealId: string, request: MealMoveRequest): Observable<PlannedMealDto> { return this.api.post<PlannedMealDto>(`${meals}/${id(mealId)}/move`, request) }
  delete(mealId: string): Observable<void> { return this.api.delete(`${meals}/${id(mealId)}`) }
  /** « Pas pris », or taken back. */
  setSkipped(mealId: string, skipped: boolean): Observable<PlannedMealDto> { return this.api.post<PlannedMealDto>(`${meals}/${id(mealId)}/skipped`, { skipped }) }
  /** The price each element would have, in order; nothing is saved (ADR 0047). */
  mealPrices(elements: MealElementInput[]): Observable<MealElementCostDto[]> { return this.api.post<MealElementCostDto[]>('/planning/meal-prices', { elements }) }
  accept(mealId: string): Observable<PlannedMealDto> { return this.api.post<PlannedMealDto>(`${meals}/${id(mealId)}/accept`, {}) }
  refuse(mealId: string, reason: string | null): Observable<PlannedMealDto> { return this.api.post<PlannedMealDto>(`${meals}/${id(mealId)}/refuse`, { reason }) }

  review(monday: string): Observable<ReviewDto> { return this.api.get<ReviewDto>(`/planning/reviews/${id(monday)}`) }
  saveReviewNote(monday: string, note: string): Observable<ReviewDto> { return this.api.put<ReviewDto>(`/planning/reviews/${id(monday)}/note`, { note }) }

  sessions(from: string, to: string): Observable<PlannedSessionDto[]> { return this.api.get<PlannedSessionDto[]>(sessions, { from, to }) }
  createSession(request: PlannedSessionRequest): Observable<PlannedSessionDto> { return this.api.post<PlannedSessionDto>(sessions, request) }
  updateSession(sessionId: string, request: PlannedSessionRequest): Observable<PlannedSessionDto> {
    return this.api.put<PlannedSessionDto>(`${sessions}/${id(sessionId)}`, request)
  }
  moveSession(sessionId: string, request: MealMoveRequest): Observable<PlannedSessionDto> {
    return this.api.post<PlannedSessionDto>(`${sessions}/${id(sessionId)}/move`, request)
  }
  deleteSession(sessionId: string): Observable<void> { return this.api.delete(`${sessions}/${id(sessionId)}`) }
  acceptSession(sessionId: string): Observable<PlannedSessionDto> { return this.api.post<PlannedSessionDto>(`${sessions}/${id(sessionId)}/accept`, {}) }
  refuseSession(sessionId: string, reason: string | null): Observable<PlannedSessionDto> {
    return this.api.post<PlannedSessionDto>(`${sessions}/${id(sessionId)}/refuse`, { reason })
  }
  /** « Faite » : a done session is created in Sport with the planned values (none for a routine). */
  sessionDone(sessionId: string): Observable<PlannedSessionDto> { return this.api.post<PlannedSessionDto>(`${sessions}/${id(sessionId)}/done`, {}) }
  sessionNotDone(sessionId: string, reason: string | null): Observable<PlannedSessionDto> {
    return this.api.post<PlannedSessionDto>(`${sessions}/${id(sessionId)}/not-done`, { reason })
  }
  /** Forgets « Faite » or « Pas faite » ; the done session « Faite » created is removed apart, with `deleteDoneSession`. */
  clearSessionOutcome(sessionId: string): Observable<PlannedSessionDto> {
    return this.api.delete<PlannedSessionDto>(`${sessions}/${id(sessionId)}/outcome`)
  }
  /** Removes a done session of Sport: the one « Faite » created, when « Faite » is undone. */
  deleteDoneSession(sportSessionId: string): Observable<void> { return this.api.delete(`/sport/sessions/${id(sportSessionId)}`) }
  sportWeek(day: string): Observable<PlannerSportWeekDto> { return this.api.get<PlannerSportWeekDto>(`/planning/sport-weeks/${id(day)}`) }

  /** Todos and household routines of the days (ADR 0050). */
  tasks(from: string, to: string): Observable<PlannedTaskDto[]> { return this.api.get<PlannedTaskDto[]>('/planning/tasks', { from, to }) }
  /** Ticks or unticks a task; a routine is ticked today, and unticked by removing its pass. */
  tickTask(task: PlannedTaskDto): Observable<unknown> {
    const done = task.state === 'done'
    if (task.kind === 'todo') return this.api.post(`${todos}/${id(task.id)}/${done ? 'reopen' : 'complete'}`, {})
    const routine = `/tasks/routines/${id(task.id)}`
    return done ? this.api.delete(`${routine}/passes/${id(task.passId!)}`) : this.api.post(`${routine}/done`, {})
  }
  /** A todo's new day and time (null: the strip of the day), and its duration when it changes. */
  moveTodo(todoId: string, request: { dueOn: string, dueAt: string | null, durationMinutes?: number }): Observable<unknown> {
    return this.api.post(`${todos}/${id(todoId)}/move`, request)
  }
  createTodo(fields: TaskFields): Observable<unknown> { return this.api.post(todos, { ...fields, notes: null, priority: 'normal', tags: [], projectId: null }) }
  /** The API replaces the whole todo: it is read again so that its other fields stay as they are. */
  updateTodo(todoId: string, fields: TaskFields): Observable<unknown> {
    return this.api.get<{ notes: string | null, priority: string, tags: string[], projectId: string | null }>(`${todos}/${id(todoId)}`)
      .pipe(switchMap(({ notes, priority, tags, projectId }) => this.api.put(`${todos}/${id(todoId)}`, { notes, priority, tags, projectId, ...fields })))
  }
  abandonTodo(todoId: string): Observable<unknown> { return this.api.post(`${todos}/${id(todoId)}/abandon`, {}) }

  /** Day statuses (ADR 0039) of every profile; the page keeps the main profile's. */
  workdays(from: string, to: string): Observable<WorkdayDto[]> { return this.api.get<WorkdayDto[]>(workdays, { from, to }) }
  /** Sets or replaces the status of a day (main profile unless one is named). */
  setWorkday(request: WorkdayRequest): Observable<WorkdayDto> { return this.api.put<WorkdayDto>(workdays, request) }
  deleteWorkday(workdayId: string): Observable<void> { return this.api.delete(`${workdays}/${id(workdayId)}`) }

  sports(): Observable<SportChoice[]> { return this.api.get<{ sports: SportChoice[] }>('/sport/catalog').pipe(map(catalog => catalog.sports)) }
  /** Active session templates of the household. */
  templates(): Observable<TemplateChoice[]> {
    return this.api.get<(TemplateChoice & { isArchived: boolean })[]>('/sport/templates').pipe(map(list => list.filter(t => !t.isArchived)
      .map(t => ({ id: t.id, name: t.name, sport: t.sport, durationMinutes: t.durationMinutes, distanceKm: t.distanceKm }))))
  }
  /** The main profile's routines. */
  routines(): Observable<RoutineChoice[]> {
    return this.api.get<{ routine: RoutineChoice }[]>('/sport/routines').pipe(map(list => list.map(r => ({ id: r.routine.id, name: r.routine.name }))))
  }
  garmin(): Observable<GarminLine> { return this.api.get<GarminLine>('/account/garmin') }
  requestGarminSync(): Observable<GarminLine> { return this.api.post<GarminLine>('/account/garmin/sync', {}) }

  proposals(): Observable<MealProposalDto[]> { return this.api.get<MealProposalDto[]>('/planning/proposals') }
  decide(proposalId: string, accept: boolean, reason: string | null = null): Observable<MealProposalDto> {
    return this.api.post<MealProposalDto>(`/planning/proposals/${id(proposalId)}/${accept ? 'accept' : 'refuse'}`, { reason })
  }

  rules(): Observable<PlannerRulesDto> { return this.api.get<PlannerRulesDto>('/planning/rules') }
  writeRules(text: string): Observable<PlannerRulesDto> { return this.api.put<PlannerRulesDto>('/planning/rules', { text }) }

  profiles(): Observable<MealProfile[]> {
    return this.api.get<{ memberProfiles: MealProfile[] }>('/households/members').pipe(map(response => response.memberProfiles))
  }
  /** Library recipes (never a suggested or rejected one) and foods, for an element. */
  recipes(): Observable<RecipeChoice[]> {
    return this.api.get<{ id: string, name: string, ingredients: { foodItemId: string, quantity: number, unit: string }[] }[]>('/food/recipes')
      .pipe(map(list => list.map(r => ({ id: r.id, name: r.name, ingredients: r.ingredients.map(i => ({ foodId: i.foodItemId, quantity: i.quantity, unit: i.unit })) }))))
  }
  foods(): Observable<FoodChoice[]> {
    // The nutrition base (« 100 g », « 100 ml », « 1 pièce ») gives the unit first offered for a quantity.
    return this.api.get<{ id: string, name: string, isArchived?: boolean, referenceUnit: string }[]>('/food/foods')
      .pipe(map(list => list.map(f => ({ id: f.id, name: f.name, unit: f.referenceUnit.split(' ')[1] ?? 'g', archived: !!f.isArchived }))))
  }
}

/** What the Semainier shows of the Garmin link: the last and next sync (ADR 0019, ADR 0036). */
export interface GarminLine { state: string, lastSuccessAt: string | null, nextSyncAt: string | null, syncRequested: boolean }
