import { inject, Injectable } from '@angular/core'
import { from, switchMap, type Observable } from 'rxjs'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { LIBRARY_IMAGE, reduceImage } from '@/app/shared/image-reduction'
import type { VideoGameCreateRequest, VideoGameDto, VideoGameProgressRequest, VideoGameRequest } from './video-games.models'

const id = (value: string) => encodeURIComponent(value)
const base = '/video-games/games'

/** Every HTTP call of the Video games screens (ADR 0042). */
@Injectable({ providedIn: 'root' })
export class VideoGamesApiService {
  private readonly api = inject(LifeosApiService)

  /** Every game of every state; the library filters on the client. */
  games(): Observable<VideoGameDto[]> { return this.api.get<VideoGameDto[]>(base, { state: 'any' }) }
  game(gameId: string): Observable<VideoGameDto> { return this.api.get<VideoGameDto>(`${base}/${id(gameId)}`) }
  genres(): Observable<string[]> { return this.api.get<string[]>('/video-games/genres') }
  create(request: VideoGameCreateRequest): Observable<VideoGameDto> { return this.api.post<VideoGameDto>(base, request) }
  update(gameId: string, request: VideoGameRequest): Observable<VideoGameDto> { return this.api.put<VideoGameDto>(`${base}/${id(gameId)}`, request) }
  delete(gameId: string): Observable<void> { return this.api.delete(`${base}/${id(gameId)}`) }

  wanted(gameId: string): Observable<VideoGameDto> { return this.api.post<VideoGameDto>(`${base}/${id(gameId)}/wanted`, {}) }
  toPlay(gameId: string): Observable<VideoGameDto> { return this.api.post<VideoGameDto>(`${base}/${id(gameId)}/to-play`, {}) }
  start(gameId: string): Observable<VideoGameDto> { return this.api.post<VideoGameDto>(`${base}/${id(gameId)}/start`, {}) }
  finish(gameId: string): Observable<VideoGameDto> { return this.api.post<VideoGameDto>(`${base}/${id(gameId)}/finish`, {}) }
  drop(gameId: string, reason: string | null): Observable<VideoGameDto> {
    return this.api.post<VideoGameDto>(`${base}/${id(gameId)}/drop`, { reason })
  }
  notWanted(gameId: string, reason: string | null): Observable<VideoGameDto> {
    return this.api.post<VideoGameDto>(`${base}/${id(gameId)}/not-wanted`, { reason })
  }
  veryWanted(gameId: string, veryWanted: boolean): Observable<VideoGameDto> {
    return this.api.put<VideoGameDto>(`${base}/${id(gameId)}/very-wanted`, { veryWanted })
  }
  accept(gameId: string): Observable<VideoGameDto> { return this.api.post<VideoGameDto>(`${base}/${id(gameId)}/accept`, {}) }
  progress(gameId: string, request: VideoGameProgressRequest): Observable<VideoGameDto> {
    return this.api.put<VideoGameDto>(`${base}/${id(gameId)}/progress`, request)
  }

  /** A profile's current rating and comment; both null remove it. */
  rate(gameId: string, profileId: string, rating: number | null, comment: string | null): Observable<VideoGameDto> {
    return this.api.put<VideoGameDto>(`${base}/${id(gameId)}/ratings/${id(profileId)}`, { rating, comment })
  }

  /** Asks IGDB again, with the right page (or its number) when the game was matched with another one. */
  refreshIgdb(gameId: string, igdb: string | null): Observable<VideoGameDto> {
    return this.api.post<VideoGameDto>(`${base}/${id(gameId)}/igdb`, { igdb })
  }

  /** Reduces the picture, then uploads it; returns the updated game. */
  uploadCover(gameId: string, file: File): Observable<VideoGameDto> {
    return from(reduceImage(file, LIBRARY_IMAGE)).pipe(switchMap(image => {
      const form = new FormData()
      form.append('image', image)
      return this.api.put<VideoGameDto>(`${base}/${id(gameId)}/image`, form)
    }))
  }
  removeCover(gameId: string): Observable<void> { return this.api.delete(`${base}/${id(gameId)}/image`) }
}
