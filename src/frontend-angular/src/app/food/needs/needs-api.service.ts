import { inject, Injectable } from '@angular/core'
import type { Observable } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import type {
  FoodNeedsDto, FoodTrialDto, KitchenEquipmentDto, KitchenEquipmentRequest, NeedRuleCreateRequest, NeedRuleDto, NeedRuleRequest,
  NeedTrialRequest,
} from './needs.models'

const id = (value: string) => encodeURIComponent(value)
const base = '/food/needs'

/** Every HTTP call of the food needs page (ADR 0030). Journal calls return the whole need. */
@Injectable({ providedIn: 'root' })
export class NeedsApiService {
  private readonly api = inject(LifeosApiService)

  needs(): Observable<FoodNeedsDto> { return this.api.get<FoodNeedsDto>(base) }
  trialsOfFood(foodId: string): Observable<FoodTrialDto[]> { return this.api.get<FoodTrialDto[]>(`${base}/foods/${id(foodId)}/trials`) }

  createRule(request: NeedRuleCreateRequest): Observable<NeedRuleDto> { return this.api.post<NeedRuleDto>(`${base}/rules`, request) }
  updateRule(ruleId: string, request: NeedRuleRequest): Observable<NeedRuleDto> {
    return this.api.put<NeedRuleDto>(`${base}/rules/${id(ruleId)}`, request)
  }
  deleteRule(ruleId: string): Observable<void> { return this.api.delete(`${base}/rules/${id(ruleId)}`) }
  changeStep(ruleId: string, step: string): Observable<NeedRuleDto> {
    return this.api.post<NeedRuleDto>(`${base}/rules/${id(ruleId)}/step`, { step })
  }
  addTrial(ruleId: string, request: NeedTrialRequest): Observable<NeedRuleDto> {
    return this.api.post<NeedRuleDto>(`${base}/rules/${id(ruleId)}/trials`, request)
  }
  updateTrial(ruleId: string, entryId: string, request: NeedTrialRequest): Observable<NeedRuleDto> {
    return this.api.put<NeedRuleDto>(`${base}/rules/${id(ruleId)}/trials/${id(entryId)}`, request)
  }
  removeEntry(ruleId: string, entryId: string): Observable<NeedRuleDto> {
    return this.api.delete<NeedRuleDto>(`${base}/rules/${id(ruleId)}/entries/${id(entryId)}`)
  }

  setNotes(profileId: string, text: string): Observable<void> { return this.api.put<void>(`${base}/profiles/${id(profileId)}/notes`, { text }) }
  setHabits(text: string): Observable<void> { return this.api.put<void>(`${base}/habits`, { text }) }

  createEquipment(request: KitchenEquipmentRequest): Observable<KitchenEquipmentDto> {
    return this.api.post<KitchenEquipmentDto>(`${base}/equipment`, request)
  }
  updateEquipment(equipmentId: string, request: KitchenEquipmentRequest): Observable<KitchenEquipmentDto> {
    return this.api.put<KitchenEquipmentDto>(`${base}/equipment/${id(equipmentId)}`, request)
  }
  deleteEquipment(equipmentId: string): Observable<void> { return this.api.delete(`${base}/equipment/${id(equipmentId)}`) }
}
