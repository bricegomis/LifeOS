import { HttpClient, HttpErrorResponse, HttpEventType, HttpParams, type HttpResponse } from '@angular/common/http'
import { inject, Injectable } from '@angular/core'
import { catchError, filter, map, Observable, of, switchMap, tap, throwError } from 'rxjs'
import { apiBaseUrl } from '@/environments/environment'
import { isCachedRead, readKey } from '@/app/core/offline/offline-rules'
import { isOffline, OfflineService } from '@/app/core/offline/offline.service'

export type ApiMethod = 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'
export type ApiQuery = Record<string, string | number | boolean | null | undefined>

@Injectable({ providedIn: 'root' })
export class LifeosApiService {
  private readonly http = inject(HttpClient)
  private readonly offline = inject(OfflineService)

  /** The home page's reads are kept on the device; without network their last copy is returned (ADR 0024). */
  get<T>(path: string, query?: ApiQuery): Observable<T> {
    const request = this.request<T>('GET', path, undefined, query)
    if (!isCachedRead(path)) return request
    const key = readKey(path, query)
    return request.pipe(
      tap(body => this.offline.saveRead(key, body)),
      catchError(error => {
        const saved = isOffline(error) ? this.offline.savedRead<T>(key) : undefined
        return saved === undefined ? throwError(() => error) : of(saved)
      }),
    )
  }

  /** Authenticated file download (images, receipt photos). */
  getBlob(path: string): Observable<Blob> {
    return this.url(path).pipe(switchMap(url => this.http.get(url, { responseType: 'blob' })))
  }

  /** A file built on demand from a request (the printed bag cards). */
  postForBlob(path: string, body: unknown): Observable<Blob> {
    return this.url(path).pipe(switchMap(url => this.http.post(url, body, { responseType: 'blob' })))
  }

  post<T>(path: string, body?: unknown): Observable<T> {
    return this.request<T>('POST', path, body)
  }

  /** POST of a form whose upload progress is reported as bytes sent out of the total (large files). */
  upload<T>(path: string, form: FormData, onProgress: (sent: number, total: number) => void): Observable<T> {
    return this.url(path).pipe(
      switchMap(url => this.http.post<T>(url, form, { reportProgress: true, observe: 'events' })),
      tap(event => { if (event.type === HttpEventType.UploadProgress && event.total) onProgress(event.loaded, event.total) }),
      filter((event): event is HttpResponse<T> => event.type === HttpEventType.Response),
      map(response => response.body as T),
    )
  }

  put<T>(path: string, body?: unknown): Observable<T> {
    return this.request<T>('PUT', path, body)
  }

  patch<T>(path: string, body?: unknown): Observable<T> {
    return this.request<T>('PATCH', path, body)
  }

  delete<T = void>(path: string): Observable<T> {
    return this.request<T>('DELETE', path)
  }

  private request<T>(method: ApiMethod, path: string, body?: unknown, query?: ApiQuery): Observable<T> {
    let params = new HttpParams()
    for (const [key, value] of Object.entries(query ?? {})) {
      if (value !== undefined && value !== null) params = params.set(key, String(value))
    }
    return this.url(path).pipe(switchMap(url => this.http.request<T>(method, url, { body, params })))
  }

  private url(path: string): Observable<string> {
    if (!apiBaseUrl) {
      return throwError(() => new Error('Configure LIFEOS_API_URL pour connecter l’application à LifeOS API.'))
    }
    return of(`${apiBaseUrl}/api${path.startsWith('/') ? path : `/${path}`}`)
  }
}

export function apiErrorMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const body = error.error
    if (typeof body === 'string' && body.trim()) return body

    if (body && typeof body === 'object') {
      const payload = body as { detail?: unknown; title?: unknown; errors?: unknown }
      if (typeof payload.detail === 'string') return payload.detail
      if (typeof payload.title === 'string') return payload.title

      if (payload.errors && typeof payload.errors === 'object') {
        const messages = Object.values(payload.errors).flatMap((value) =>
          Array.isArray(value) ? value.filter((item): item is string => typeof item === 'string') : [],
        )
        if (messages.length) return messages.join(' ')
      }
    }

    if (error.status) return `LifeOS API a répondu avec le statut HTTP ${error.status}.`
    return 'LifeOS API est inaccessible. Vérifie le réseau et la configuration CORS.'
  }

  if (error instanceof Error) {
    return error.message
  }
  return 'Une erreur inattendue est survenue lors de la communication avec LifeOS API.'
}
