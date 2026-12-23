import type { NoteDto, NoteText } from './notes.models.ts'

/**
 * Writing a page (ADR 0046): the text is saved by itself a moment after the last key, with the version it was read at.
 * A change made elsewhere is never overwritten: fields changed on one side only are put together, else the user chooses.
 * No Angular here: the page gives the calls to the API and the device's copy.
 */
export type SaveStatus = 'saved' | 'writing' | 'saving' | 'offline' | 'conflict' | 'error'
export type Choice = 'mine' | 'theirs' | 'both'

/** What a refused or failed save means. */
export type SaveFailure = { kind: 'conflict' } | { kind: 'offline' } | { kind: 'error', message: string }

/** The text not saved yet, kept on the device: a closed app loses nothing. */
export interface NoteDraft { version: number, base: NoteText, text: NoteText }

export interface NoteSessionPorts {
  save: (text: NoteText, version: number) => Promise<NoteDto>
  read: () => Promise<NoteDto>
  failure: (error: unknown) => SaveFailure
  keepDraft: (draft: NoteDraft | null) => void
  /** Something changed: status, text or note. */
  changed: () => void
  wait?: (run: () => void, ms: number) => () => void
}

const DELAY_MS = 800
const RETRY_MS = 15_000

export const textOf = (note: NoteDto): NoteText => ({ title: note.title, content: note.content, icon: note.icon ?? '', tags: [...note.tags] })

export function sameText(a: NoteText, b: NoteText): boolean {
  return a.title === b.title && a.content === b.content && a.icon === b.icon && a.tags.join('\n') === b.tags.join('\n')
}

/** Both sides started from `base`: a field changed on one side only wins; null when one field changed on both. */
export function merged(base: NoteText, mine: NoteText, theirs: NoteText): NoteText | null {
  let clash = false
  const pick = <T>(b: T, m: T, t: T): T => {
    const [bs, ms, ts] = [b, m, t].map(value => JSON.stringify(value))
    if (ms === bs || ms === ts) return t
    if (ts !== bs) clash = true
    return m
  }
  const text: NoteText = {
    title: pick(base.title, mine.title, theirs.title), content: pick(base.content, mine.content, theirs.content),
    icon: pick(base.icon, mine.icon, theirs.icon), tags: pick(base.tags, mine.tags, theirs.tags),
  }
  return clash ? null : text
}

/** « Garder les deux »: my text, then the other under a line that says where it comes from. */
export function bothTexts(mine: NoteText, theirs: NoteText): NoteText {
  return {
    ...mine, content: mine.content === theirs.content ? mine.content : `${mine.content.trimEnd()}\n\n---\n\n**Version modifiée ailleurs**\n\n${theirs.content}`,
    tags: [...mine.tags, ...theirs.tags.filter(tag => !mine.tags.some(own => own.toLowerCase() === tag.toLowerCase()))].slice(0, 20),
  }
}

export class NoteSession {
  note: NoteDto
  text: NoteText
  status: SaveStatus = 'saved'
  message = ''
  /** The page as saved elsewhere, while the user must choose. */
  theirs: NoteDto | null = null
  private base: NoteText
  /** Where the unsaved text started from; while a choice is waited for, that is not the note as it is now. */
  private origin: { version: number, base: NoteText }
  private cancel: (() => void) | null = null
  private running: Promise<void> | null = null
  private closed = false
  private readonly ports: NoteSessionPorts

  constructor(note: NoteDto, ports: NoteSessionPorts, draft: NoteDraft | null = null) {
    this.ports = ports
    this.note = note
    this.base = textOf(note)
    this.text = textOf(note)
    this.origin = { version: note.version, base: this.base }
    if (draft && !sameText(draft.text, this.base)) this.restore(draft)
    else if (draft) ports.keepDraft(null)
  }

  get dirty(): boolean { return !sameText(this.text, this.base) }

  edit(change: Partial<NoteText>): void {
    const next = { ...this.text, ...change }
    if (sameText(next, this.text)) return
    this.text = next
    this.keep()
    if (this.status === 'conflict') { this.ports.changed(); return }
    if (this.status !== 'saving') this.status = 'writing'
    this.plan(DELAY_MS)
    this.ports.changed()
  }

  /** Saves what is written now; the calls that arrive meanwhile wait for the same end. */
  flush(): Promise<void> {
    this.cancel?.()
    this.cancel = null
    this.running ??= this.saveAll().finally(() => { this.running = null })
    return this.running
  }

  /** Reads the page again when nothing is being written (back on the screen, link title found, page moved). */
  async refresh(): Promise<void> {
    const note = await this.ports.read()
    if (this.dirty || this.running || this.status === 'conflict') { this.keepPlace(note); return }
    this.adopt(note)
    this.ports.changed()
  }

  /** Takes what a call other than a save returned (favourite, move, project), without touching the text. */
  keepPlace(note: NoteDto): void {
    this.note = { ...note, title: this.note.title, content: this.note.content, icon: this.note.icon, tags: this.note.tags, version: this.note.version }
    this.ports.changed()
  }

  async resolve(choice: Choice): Promise<void> {
    const theirs = this.theirs
    if (!theirs) return
    const mine = this.text
    this.adopt(theirs)
    if (choice === 'mine') this.text = mine
    if (choice === 'both') this.text = bothTexts(mine, textOf(theirs))
    this.keep()
    this.ports.changed()
    await this.flush()
  }

  /** The page is left: the last words go now, and stay on the device until they are saved. */
  close(): void {
    this.closed = true
    if (this.dirty && this.status !== 'conflict') void this.flush()
    else this.cancel?.()
  }

  private restore(draft: NoteDraft): void {
    if (draft.version === this.note.version) this.text = draft.text
    else {
      const text = merged(draft.base, draft.text, this.base)
      this.text = text ?? draft.text
      if (!text) { this.theirs = this.note; this.status = 'conflict'; this.origin = { version: draft.version, base: draft.base }; return }
    }
    this.status = 'writing'
    this.plan(0)
  }

  private async saveAll(): Promise<void> {
    while (this.dirty && this.status !== 'conflict') {
      const sent = this.text
      this.set('saving')
      try {
        const saved = await this.ports.save(sent, this.note.version)
        const untouched = sameText(this.text, sent)
        const text = this.text
        this.adopt(saved)
        if (!untouched) { this.text = text; this.keep(); if (!this.closed) { this.set('writing'); this.plan(DELAY_MS); return } }
      } catch (error) {
        const failure = this.ports.failure(error)
        if (failure.kind !== 'conflict') { this.fail(failure); return }
        try { this.reconcile(await this.ports.read()) }
        catch (readError) { this.fail(this.ports.failure(readError)); return }
      }
    }
    if (this.status !== 'conflict') this.set('saved')
    else this.ports.changed()
  }

  /** The page changed elsewhere: put both together when no field changed twice, else ask. */
  private reconcile(theirs: NoteDto): void {
    const text = merged(this.base, this.text, textOf(theirs))
    if (!text) { this.theirs = theirs; this.status = 'conflict'; return }
    this.adopt(theirs)
    this.text = text
    this.keep()
  }

  private adopt(note: NoteDto): void {
    this.note = note
    this.base = textOf(note)
    this.text = textOf(note)
    this.origin = { version: note.version, base: this.base }
    this.theirs = null
    this.status = 'saved'
    this.message = ''
    this.ports.keepDraft(null)
  }

  private fail(failure: SaveFailure): void {
    this.message = failure.kind === 'error' ? failure.message : ''
    this.status = failure.kind === 'offline' ? 'offline' : 'error'
    if (!this.closed) this.plan(RETRY_MS)
    this.ports.changed()
  }

  private set(status: SaveStatus): void { this.status = status; this.ports.changed() }

  private keep(): void {
    this.ports.keepDraft(this.dirty ? { ...this.origin, text: this.text } : null)
  }

  private plan(ms: number): void {
    this.cancel?.()
    this.cancel = (this.ports.wait ?? wait)(() => void this.flush(), ms)
  }
}

function wait(run: () => void, ms: number): () => void {
  const timer = setTimeout(run, ms)
  return () => clearTimeout(timer)
}
