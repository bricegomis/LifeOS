export interface NoteSummaryDto {
  id: string, parentId: string | null, title: string, name: string, icon: string | null, tags: string[], isFavorite: boolean, isInbox: boolean,
  archivedAt: string | null, projectId: string | null, excerpt: string | null, createdAt: string, updatedAt: string
}
export interface NoteRefDto { id: string, name: string, icon: string | null, isArchived: boolean }
export interface NoteBacklinkDto { id: string, name: string, icon: string | null, excerpt: string | null }
export interface NoteDto extends Omit<NoteSummaryDto, 'excerpt'> {
  content: string, wantsLinkTitle: boolean, version: number, ancestors: NoteRefDto[], children: NoteRefDto[], backlinks: NoteBacklinkDto[], links: NoteRefDto[]
}
/** What is written on a page, saved together under one version (ADR 0046). */
export interface NoteText { title: string, content: string, icon: string, tags: string[] }
export type NoteState = 'active' | 'inbox' | 'favorites' | 'archived'
