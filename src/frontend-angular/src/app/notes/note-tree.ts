import type { NoteSummaryDto } from './notes.models.ts'

export interface NoteRow { note: NoteSummaryDto, depth: number, children: number, open: boolean }

const byName = (a: NoteSummaryDto, b: NoteSummaryDto) => a.name.localeCompare(b.name, 'fr', { sensitivity: 'base', numeric: true })

function childrenOf(notes: readonly NoteSummaryDto[]): Map<string | null, NoteSummaryDto[]> {
  const ids = new Set(notes.map(note => note.id))
  const children = new Map<string | null, NoteSummaryDto[]>()
  for (const note of notes) {
    // A parent outside the list (another view) leaves its page at the first level.
    const parent = note.parentId && ids.has(note.parentId) ? note.parentId : null
    children.set(parent, [...children.get(parent) ?? [], note])
  }
  for (const list of children.values()) list.sort(byName)
  return children
}

/** The tree as rows, each page before its subpages; the subpages of a page of `folded` are left out. */
export function treeRows(notes: readonly NoteSummaryDto[], folded: ReadonlySet<string> = new Set()): NoteRow[] {
  const children = childrenOf(notes)
  const rows: NoteRow[] = []
  const add = (parent: string | null, depth: number): void => {
    for (const note of children.get(parent) ?? []) {
      const count = children.get(note.id)?.length ?? 0
      const open = !folded.has(note.id)
      rows.push({ note, depth, children: count, open })
      if (count && open) add(note.id, depth + 1)
    }
  }
  add(null, 0)
  return rows
}

/** Where a page may go: anywhere but under itself, its subpages, or the notes still « À trier ». */
export function moveTargets(notes: readonly NoteSummaryDto[], movedId: string): NoteRow[] {
  return treeRows(notes.filter(note => !note.isInbox || note.id === movedId), new Set([movedId])).filter(row => row.note.id !== movedId)
}

/** The page shown and its parents are never folded away. */
export function unfoldedTo(notes: readonly NoteSummaryDto[], folded: ReadonlySet<string>, id: string | null): Set<string> {
  const parents = new Map(notes.map(note => [note.id, note.parentId]))
  const next = new Set(folded)
  for (let parent = id ? parents.get(id) ?? null : null, steps = 0; parent && steps < notes.length; parent = parents.get(parent) ?? null, steps++) next.delete(parent)
  return next
}

/** The labels of the notes, each once whatever its case. */
export function tagsOf(notes: readonly NoteSummaryDto[]): string[] {
  const tags = new Map<string, string>()
  for (const tag of notes.flatMap(note => note.tags)) if (!tags.has(tag.toLocaleLowerCase('fr'))) tags.set(tag.toLocaleLowerCase('fr'), tag)
  return [...tags.values()].sort((a, b) => a.localeCompare(b, 'fr', { sensitivity: 'base' }))
}

export function hasTag(note: NoteSummaryDto, tag: string): boolean {
  return !tag || note.tags.some(value => value.toLocaleLowerCase('fr') === tag.toLocaleLowerCase('fr'))
}
