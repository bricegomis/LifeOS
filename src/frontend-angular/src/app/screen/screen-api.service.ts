import { inject, Injectable } from '@angular/core'
import { from, switchMap, type Observable } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { LIBRARY_IMAGE, reduceImage } from '@/app/shared/image-reduction'
import type {
  ScreenAbandonRequest, ScreenFinishRequest, ScreenPastViewingRequest, ScreenTitleCreateRequest, ScreenTitleDto, ScreenTitleRequest,
  ScreenViewingUpdateRequest,
} from './screen.models'

const id = (value: string) => encodeURIComponent(value)
const base = '/screen/titles'

/** Every HTTP call of the Films and series screens (ADR 0025). Titles belong to the household; without a profile, the API uses the main one. */
@Injectable({ providedIn: 'root' })
export class ScreenApiService {
  private readonly api = inject(LifeosApiService)

  /** Every title (suggested and « pas pour moi » included); the library filters on the client. */
  titles(): Observable<ScreenTitleDto[]> { return this.api.get<ScreenTitleDto[]>(base, { state: 'any' }) }
  title(titleId: string): Observable<ScreenTitleDto> { return this.api.get<ScreenTitleDto>(`${base}/${id(titleId)}`) }
  genres(): Observable<string[]> { return this.api.get<string[]>(`${base}/genres`) }
  create(request: ScreenTitleCreateRequest): Observable<ScreenTitleDto> { return this.api.post<ScreenTitleDto>(base, request) }
  update(titleId: string, request: ScreenTitleRequest): Observable<ScreenTitleDto> { return this.api.put<ScreenTitleDto>(`${base}/${id(titleId)}`, request) }
  delete(titleId: string): Observable<void> { return this.api.delete(`${base}/${id(titleId)}`) }

  addSeason(titleId: string, episodeCount: number): Observable<ScreenTitleDto> {
    return this.api.post<ScreenTitleDto>(`${base}/${id(titleId)}/seasons`, { episodeCount })
  }
  removeSeason(titleId: string, season: number): Observable<ScreenTitleDto> {
    return this.api.delete<ScreenTitleDto>(`${base}/${id(titleId)}/seasons/${season}`)
  }
  rateSeason(titleId: string, season: number, rating: number | null): Observable<ScreenTitleDto> {
    return this.api.put<ScreenTitleDto>(`${base}/${id(titleId)}/seasons/${season}/rating`, { rating })
  }
  /** Ticks an episode; `upTo` also ticks every episode before it (« Vu jusqu'ici »). */
  tick(titleId: string, episodeId: string, upTo = false): Observable<ScreenTitleDto> {
    return this.api.post<ScreenTitleDto>(`${base}/${id(titleId)}/episodes/${id(episodeId)}/tick`, { day: null, upTo })
  }
  untick(titleId: string, episodeId: string): Observable<ScreenTitleDto> {
    return this.api.delete<ScreenTitleDto>(`${base}/${id(titleId)}/episodes/${id(episodeId)}/tick`)
  }

  finish(titleId: string, request: ScreenFinishRequest): Observable<ScreenTitleDto> { return this.api.post<ScreenTitleDto>(`${base}/${id(titleId)}/finish`, request) }
  abandon(titleId: string, request: ScreenAbandonRequest): Observable<ScreenTitleDto> { return this.api.post<ScreenTitleDto>(`${base}/${id(titleId)}/abandon`, request) }
  /** The quick « Vu » of a film, for the profiles given who have not seen it (none = the main profile). */
  markSeen(titleId: string, profileIds: string[]): Observable<ScreenTitleDto> {
    return this.api.post<ScreenTitleDto>(`${base}/${id(titleId)}/seen`, { profileIds })
  }
  /** Undoes it: each profile given leaves their last viewing seen to the end. */
  unmarkSeen(titleId: string, profileIds: string[]): Observable<ScreenTitleDto> {
    return this.api.post<ScreenTitleDto>(`${base}/${id(titleId)}/unseen`, { profileIds })
  }
  resume(titleId: string): Observable<ScreenTitleDto> { return this.api.post<ScreenTitleDto>(`${base}/${id(titleId)}/resume`, {}) }
  rewatch(titleId: string): Observable<ScreenTitleDto> { return this.api.post<ScreenTitleDto>(`${base}/${id(titleId)}/rewatch`, { day: null }) }
  addPastViewing(titleId: string, request: ScreenPastViewingRequest): Observable<ScreenTitleDto> {
    return this.api.post<ScreenTitleDto>(`${base}/${id(titleId)}/viewings`, request)
  }
  /** Puts a title back among the suggestions (the undo of « Déjà vu »). */
  suggest(titleId: string, reason: string, forProfiles: string[]): Observable<ScreenTitleDto> {
    return this.api.post<ScreenTitleDto>(`${base}/${id(titleId)}/suggestion`, { reason, forProfiles })
  }
  /** Removes the viewing added by « Déjà vu » on `suggested` (the title as it was) and suggests it again. */
  undoAlreadySeen(suggested: ScreenTitleDto, viewingId: string): Observable<ScreenTitleDto> {
    return this.removeViewing(suggested.id, viewingId).pipe(
      switchMap(() => this.suggest(suggested.id, suggested.suggestionReason ?? '', suggested.suggestedFor)))
  }
  updateViewing(titleId: string, viewingId: string, request: ScreenViewingUpdateRequest): Observable<ScreenTitleDto> {
    return this.api.put<ScreenTitleDto>(`${base}/${id(titleId)}/viewings/${id(viewingId)}`, request)
  }
  removeViewing(titleId: string, viewingId: string): Observable<ScreenTitleDto> {
    return this.api.delete<ScreenTitleDto>(`${base}/${id(titleId)}/viewings/${id(viewingId)}`)
  }

  notWanted(titleId: string, reason: string | null): Observable<ScreenTitleDto> {
    return this.api.post<ScreenTitleDto>(`${base}/${id(titleId)}/not-wanted`, { reason })
  }
  clearNotWanted(titleId: string): Observable<ScreenTitleDto> { return this.api.delete<ScreenTitleDto>(`${base}/${id(titleId)}/not-wanted`) }
  accept(titleId: string): Observable<ScreenTitleDto> { return this.api.post<ScreenTitleDto>(`${base}/${id(titleId)}/accept`, {}) }

  /** Asks the rating sites again (ADR 0027), with the right TMDB id when the title was matched with another one. */
  refreshRatings(titleId: string, tmdbId: number | null): Observable<ScreenTitleDto> {
    return this.api.post<ScreenTitleDto>(`${base}/${id(titleId)}/ratings`, { tmdbId })
  }

  /** Reduces the picture, then uploads it; returns the updated title. */
  uploadPoster(titleId: string, file: File): Observable<ScreenTitleDto> {
    return from(reduceImage(file, LIBRARY_IMAGE)).pipe(switchMap(image => {
      const form = new FormData()
      form.append('image', image)
      return this.api.put<ScreenTitleDto>(`${base}/${id(titleId)}/image`, form)
    }))
  }
  removePoster(titleId: string): Observable<void> { return this.api.delete(`${base}/${id(titleId)}/image`) }
}
