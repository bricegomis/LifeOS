import { HttpErrorResponse } from '@angular/common/http'
import { inject, Injectable, signal } from '@angular/core'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { RECEIPT_PHOTO, reduceImage } from '@/app/shared/image-reduction'
import { isOffline } from '@/app/core/offline/offline.service'
import type { SaveFailure } from './note-session'
import type { NoteDto, NoteFileDto, NoteState, NoteSummaryDto, NoteText } from './notes.models'

/** Every call of the Notes module (ADR 0046). */
@Injectable({ providedIn: 'root' })
export class NotesApiService {
  private readonly api = inject(LifeosApiService)
  /** A page is being written: on a small computer screen, the list leaves its place to the text and its preview. */
  readonly writing = signal(false)
  /** Goes up after a change the list shows (title, place, state), so the list reads itself again. */
  readonly changes = signal(0)

  list(state: NoteState, query = ''): Promise<NoteSummaryDto[]> {
    return firstValueFrom(this.api.get<NoteSummaryDto[]>('/notes/pages', { state, query: query || null }))
  }

  read(id: string): Promise<NoteDto> { return firstValueFrom(this.api.get<NoteDto>(page(id))) }

  create(note: { title?: string, content?: string, parentId?: string | null, projectId?: string | null, inbox?: boolean }): Promise<NoteDto> {
    return this.changing(firstValueFrom(this.api.post<NoteDto>('/notes/pages', note)))
  }

  save(id: string, text: NoteText, version: number): Promise<NoteDto> {
    return this.changing(firstValueFrom(this.api.put<NoteDto>(page(id), { ...text, icon: text.icon || null, version })))
  }

  move(id: string, parentId: string | null): Promise<NoteDto> { return this.changing(firstValueFrom(this.api.post<NoteDto>(`${page(id)}/move`, { parentId }))) }

  favorite(id: string, favorite: boolean): Promise<NoteDto> { return this.changing(firstValueFrom(this.api.put<NoteDto>(`${page(id)}/favorite`, { favorite }))) }

  project(id: string, projectId: string | null): Promise<NoteDto> { return this.changing(firstValueFrom(this.api.put<NoteDto>(`${page(id)}/project`, { projectId }))) }

  archive(id: string): Promise<NoteDto> { return this.changing(firstValueFrom(this.api.post<NoteDto>(`${page(id)}/archive`))) }

  restore(id: string): Promise<NoteDto> { return this.changing(firstValueFrom(this.api.post<NoteDto>(`${page(id)}/restore`))) }

  delete(id: string): Promise<void> { return this.changing(firstValueFrom(this.api.delete(page(id)))) }

  /** A photo is reduced like a receipt's, so its small print stays readable. */
  async addFile(id: string, file: File): Promise<NoteFileDto> {
    const upload = file.type.startsWith('image/') ? await reduceImage(file, RECEIPT_PHOTO) : file
    const form = new FormData()
    form.append('file', upload, upload.name)
    return firstValueFrom(this.api.post<NoteFileDto>(`${page(id)}/files`, form))
  }

  file(id: string): Promise<Blob> { return firstValueFrom(this.api.getBlob(`/notes/files/${encodeURIComponent(id)}`)) }

  deleteFile(id: string): Promise<void> { return firstValueFrom(this.api.delete(`/notes/files/${encodeURIComponent(id)}`)) }

  /** The household's projects, read through the Tasks endpoints (a page may be attached to one). */
  projects(): Promise<{ id: string, title: string }[]> { return firstValueFrom(this.api.get<{ id: string, title: string }[]>('/tasks/projects')) }

  private async changing<T>(call: Promise<T>): Promise<T> {
    const result = await call
    this.changes.update(count => count + 1)
    return result
  }
}

const page = (id: string): string => `/notes/pages/${encodeURIComponent(id)}`

/** What a failed save means for the page being written. */
export function saveFailure(error: unknown): SaveFailure {
  if (isOffline(error)) return { kind: 'offline' }
  if (error instanceof HttpErrorResponse && error.status === 409) return { kind: 'conflict' }
  return { kind: 'error', message: apiErrorMessage(error) }
}
