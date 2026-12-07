import { inject, Injectable } from '@angular/core'
import { from, switchMap, type Observable } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { LIBRARY_IMAGE, reduceImage } from '@/app/shared/image-reduction'
import type { BoardGameCreateRequest, BoardGameDto, BoardGameRequest } from './games.models'

const id = (value: string) => encodeURIComponent(value)
const base = '/games/board-games'

/** Every HTTP call of the Board games screens (ADR 0029). */
@Injectable({ providedIn: 'root' })
export class GamesApiService {
  private readonly api = inject(LifeosApiService)

  /** Every game and extension of every state; the library filters on the client. */
  games(): Observable<BoardGameDto[]> { return this.api.get<BoardGameDto[]>(base, { state: 'any' }) }
  game(gameId: string): Observable<BoardGameDto> { return this.api.get<BoardGameDto>(`${base}/${id(gameId)}`) }
  categories(): Observable<string[]> { return this.api.get<string[]>('/games/categories') }
  create(request: BoardGameCreateRequest): Observable<BoardGameDto> { return this.api.post<BoardGameDto>(base, request) }
  update(gameId: string, request: BoardGameRequest): Observable<BoardGameDto> { return this.api.put<BoardGameDto>(`${base}/${id(gameId)}`, request) }
  delete(gameId: string): Observable<void> { return this.api.delete(`${base}/${id(gameId)}`) }

  home(gameId: string): Observable<BoardGameDto> { return this.api.post<BoardGameDto>(`${base}/${id(gameId)}/home`, {}) }
  wanted(gameId: string): Observable<BoardGameDto> { return this.api.post<BoardGameDto>(`${base}/${id(gameId)}/wanted`, {}) }
  veryWanted(gameId: string, veryWanted: boolean): Observable<BoardGameDto> {
    return this.api.put<BoardGameDto>(`${base}/${id(gameId)}/very-wanted`, { veryWanted })
  }
  gone(gameId: string, day: string | null, reason: string | null): Observable<BoardGameDto> {
    return this.api.post<BoardGameDto>(`${base}/${id(gameId)}/gone`, { day, reason })
  }
  notWanted(gameId: string, reason: string | null): Observable<BoardGameDto> {
    return this.api.post<BoardGameDto>(`${base}/${id(gameId)}/not-wanted`, { reason })
  }
  accept(gameId: string): Observable<BoardGameDto> { return this.api.post<BoardGameDto>(`${base}/${id(gameId)}/accept`, {}) }

  /** A profile's current rating and comment; both null remove it. */
  rate(gameId: string, profileId: string, rating: number | null, comment: string | null): Observable<BoardGameDto> {
    return this.api.put<BoardGameDto>(`${base}/${id(gameId)}/ratings/${id(profileId)}`, { rating, comment })
  }

  /** Asks BoardGameGeek again, with the right page (or its number) when the game was matched with another one. */
  refreshBgg(gameId: string, bgg: string | null): Observable<BoardGameDto> {
    return this.api.post<BoardGameDto>(`${base}/${id(gameId)}/bgg`, { bgg })
  }

  /** Reduces the picture, then uploads it; returns the updated game. */
  uploadBox(gameId: string, file: File): Observable<BoardGameDto> {
    return from(reduceImage(file, LIBRARY_IMAGE)).pipe(switchMap(image => {
      const form = new FormData()
      form.append('image', image)
      return this.api.put<BoardGameDto>(`${base}/${id(gameId)}/image`, form)
    }))
  }
  removeBox(gameId: string): Observable<void> { return this.api.delete(`${base}/${id(gameId)}/image`) }
}
