import { inject, Injectable } from '@angular/core'
import { map, type Observable } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import type { LibraryChoice, MealMoveRequest, MealProfile, MealProposalDto, PlannedMealDto, PlannedMealRequest, PlannerRulesDto } from './planning.models'

const id = (value: string) => encodeURIComponent(value)
const meals = '/planning/meals'

/** Every HTTP call of the Semainier (ADR 0035). Recipes and foods are read through the Food endpoints, never its code. */
@Injectable({ providedIn: 'root' })
export class PlanningApiService {
  private readonly api = inject(LifeosApiService)

  meals(from: string, to: string): Observable<PlannedMealDto[]> { return this.api.get<PlannedMealDto[]>(meals, { from, to }) }
  create(request: PlannedMealRequest): Observable<PlannedMealDto> { return this.api.post<PlannedMealDto>(meals, request) }
  update(mealId: string, request: PlannedMealRequest): Observable<PlannedMealDto> { return this.api.put<PlannedMealDto>(`${meals}/${id(mealId)}`, request) }
  move(mealId: string, request: MealMoveRequest): Observable<PlannedMealDto> { return this.api.post<PlannedMealDto>(`${meals}/${id(mealId)}/move`, request) }
  delete(mealId: string): Observable<void> { return this.api.delete(`${meals}/${id(mealId)}`) }
  accept(mealId: string): Observable<PlannedMealDto> { return this.api.post<PlannedMealDto>(`${meals}/${id(mealId)}/accept`, {}) }
  refuse(mealId: string, reason: string | null): Observable<PlannedMealDto> { return this.api.post<PlannedMealDto>(`${meals}/${id(mealId)}/refuse`, { reason }) }

  proposals(): Observable<MealProposalDto[]> { return this.api.get<MealProposalDto[]>('/planning/proposals') }
  decide(proposalId: string, accept: boolean, reason: string | null = null): Observable<MealProposalDto> {
    return this.api.post<MealProposalDto>(`/planning/proposals/${id(proposalId)}/${accept ? 'accept' : 'refuse'}`, { reason })
  }

  rules(): Observable<PlannerRulesDto> { return this.api.get<PlannerRulesDto>('/planning/rules') }
  writeRules(text: string): Observable<PlannerRulesDto> { return this.api.put<PlannerRulesDto>('/planning/rules', { text }) }

  profiles(): Observable<MealProfile[]> {
    return this.api.get<{ memberProfiles: MealProfile[] }>('/households/members').pipe(map(response => response.memberProfiles))
  }
  /** Library recipes (never a suggested or rejected one) and active foods, for an element. */
  recipes(): Observable<LibraryChoice[]> { return this.api.get<LibraryChoice[]>('/food/recipes').pipe(map(list => list.map(r => ({ id: r.id, name: r.name })))) }
  foods(): Observable<LibraryChoice[]> {
    return this.api.get<(LibraryChoice & { isArchived?: boolean })[]>('/food/foods')
      .pipe(map(list => list.filter(f => !f.isArchived).map(f => ({ id: f.id, name: f.name }))))
  }
}
