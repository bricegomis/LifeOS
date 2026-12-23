import { Component, computed, DestroyRef, effect, inject, signal, untracked, viewChild } from '@angular/core'
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatMenuModule } from '@angular/material/menu'
import { MatSnackBar } from '@angular/material/snack-bar'
import { BreakpointObserver } from '@angular/cdk/layout'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { map } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { isOffline, OfflineService } from '@/app/core/offline/offline.service'
import { parisToday } from '@/app/core/paris-day'
import { UsagesService } from '@/app/core/usages/usages.service'
import { HANDSET_QUERY } from '@/app/shared/ui/breakpoints'
import { ConfirmService } from '@/app/shared/ui/confirm'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { NoteEditorComponent } from './note-editor.component'
import { askNotePlace } from './note-move-dialog.component'
import { NoteSession, type Choice, type NoteDraft, type SaveStatus } from './note-session'
import { fileLine, fileRefusal, fileSize, noteDay, parseTags, toggleTask } from './note-text'
import { NoteViewComponent } from './note-view.component'
import { NotesApiService, saveFailure } from './notes-api.service'
import type { NoteDto, NoteFileDto, NoteSummaryDto, NoteText } from './notes.models'

const STATUS: Record<SaveStatus, string> = {
  saved: 'Enregistré', writing: 'Enregistrement…', saving: 'Enregistrement…', offline: 'Hors ligne : ton texte est gardé sur cet appareil et partira tout seul.',
  conflict: 'Enregistrement en pause', error: '',
}

/**
 * One page (ADR 0046): read, with checkboxes to tick, subpages and the pages that cite it; or written in Markdown, saved by
 * itself (`NoteSession`), beside its preview on the computer.
 */
@Component({
  selector: 'app-note-page',
  standalone: true,
  imports: [FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatMenuModule, NoteEditorComponent, NoteViewComponent, RouterLink, SkeletonComponent],
  template: `
    @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
    @if (note(); as n) {
      <article class="note" [class.is-editing]="editing()">
        <header class="head">
          <nav class="crumbs" aria-label="Pages parentes">
            <a routerLink="/notes">Notes</a>
            @for (a of n.ancestors; track a.id) { <span aria-hidden="true">›</span><a [routerLink]="['/notes/page', a.id]">{{ a.name }}</a> }
          </nav>
          <button mat-icon-button type="button" (click)="favorite(n)" [attr.aria-pressed]="n.isFavorite" aria-label="Favori" title="Favori">
            <mat-icon [class.is-favorite]="n.isFavorite" [svgIcon]="n.isFavorite ? 'star_fill' : 'star'" /></button>
          <button mat-icon-button type="button" [matMenuTriggerFor]="menu" aria-label="Autres actions" title="Autres actions"><mat-icon svgIcon="more_vert" /></button>
          <mat-menu #menu="matMenu" xPosition="before">
            @if (n.archivedAt) {
              <button mat-menu-item type="button" (click)="restore(n)"><mat-icon svgIcon="unarchive" />Restaurer</button>
              <button mat-menu-item type="button" (click)="remove(n)"><mat-icon svgIcon="delete" />Supprimer définitivement</button>
            } @else {
              @if (editing() && handset()) {
                <button mat-menu-item type="button" (click)="preview.set(!preview())"><mat-icon [svgIcon]="preview() ? 'edit' : 'visibility'" />{{ preview() ? 'Revenir au texte' : 'Aperçu' }}</button>
              }
              <button mat-menu-item type="button" (click)="move(n)"><mat-icon svgIcon="drive_file_move" />Déplacer</button>
              @if (tasksOn()) {
                @if (n.projectId) { <button mat-menu-item type="button" (click)="setProject(n, null)"><mat-icon svgIcon="link_off" />Détacher du projet</button> }
                @else if (projects().length) { <button mat-menu-item type="button" [matMenuTriggerFor]="projectMenu"><mat-icon svgIcon="link" />Rattacher à un projet</button> }
              }
              <button mat-menu-item type="button" (click)="archive(n)"><mat-icon svgIcon="archive" />Archiver</button>
            }
          </mat-menu>
          <mat-menu #projectMenu="matMenu">
            @for (p of projects(); track p.id) { <button mat-menu-item type="button" (click)="setProject(n, p.id)">{{ p.title }}</button> }
          </mat-menu>
          @if (!n.archivedAt) { <button mat-flat-button type="button" (click)="toggleEdit()">{{ editing() ? 'Terminé' : 'Modifier' }}</button> }
        </header>

        @if (status() === 'conflict') {
          <div class="lo-notice conflict" role="alert">
            <strong>Cette page a été modifiée ailleurs pendant que tu écrivais.</strong>
            <span>Rien n’est perdu : ton texte est gardé sur cet appareil.</span>
            <div class="lo-actions">
              <button mat-flat-button type="button" (click)="resolve('mine')">Garder la mienne</button>
              <button mat-stroked-button type="button" (click)="resolve('theirs')">Prendre l’autre</button>
              <button mat-stroked-button type="button" (click)="resolve('both')">Garder les deux</button>
            </div>
          </div>
        }
        @if (n.archivedAt) { <p class="lo-notice" role="status">Page archivée. Restaure-la pour la modifier.</p> }

        <div class="columns">
          @if (editing() && !(handset() && preview())) {
            <section class="write" aria-label="Texte">
              <div class="fields">
                <mat-form-field appearance="outline" subscriptSizing="dynamic" class="icon-field">
                  <mat-label>Icône</mat-label>
                  <input matInput name="icon" maxlength="32" autocomplete="off" [ngModel]="text().icon" (ngModelChange)="edit({ icon: $event })" />
                </mat-form-field>
                <mat-form-field appearance="outline" subscriptSizing="dynamic" class="title-field">
                  <mat-label>Titre</mat-label>
                  <input matInput name="title" maxlength="200" autocomplete="off" [ngModel]="text().title" (ngModelChange)="edit({ title: $event })" (keydown.enter)="$event.preventDefault(); editor()?.focus()" />
                </mat-form-field>
              </div>
              <mat-form-field appearance="outline" subscriptSizing="dynamic">
                <mat-label>Étiquettes, séparées par des virgules</mat-label>
                <input matInput name="tags" autocomplete="off" autocapitalize="off" [ngModel]="tagText()" (ngModelChange)="writeTags($event)" />
              </mat-form-field>
              <p class="status" [class.is-error]="status() === 'error'" role="status">{{ sending() ? 'Envoi de ' + sending() + '…' : statusText() }}</p>
              <app-note-editor [value]="text().content" [pages]="linkable()" (typed)="edit({ content: $event })" (files)="attach($event)" />
            </section>
          }
          @if (!editing() || !handset() || preview()) {
            <section class="read" [attr.aria-label]="editing() ? 'Aperçu' : 'Page'">
              <h1>{{ text().icon ? text().icon + ' ' : '' }}{{ text().title || n.name }}</h1>
              @if (text().tags.length || projectName()) {
                <div class="lo-tags">
                  @for (t of text().tags; track t) { <span class="lo-tag">#{{ t }}</span> }
                  @if (projectName(); as name) { <a class="lo-tag is-ok" [routerLink]="['/tasks/project', n.projectId]">Projet {{ name }}</a> }
                </div>
              }
              @if (n.wantsLinkTitle) { <p class="lo-muted" role="status">Je récupère le titre du lien…</p> }
              @if (text().content.trim()) {
                <app-note-view [content]="text().content" [links]="known()" [editable]="!n.archivedAt" (ticked)="tick($event)" (opened)="open($event)" (created)="create($event)" (fileOpened)="openFile($event)" />
              } @else if (!editing()) { <p class="lo-muted">Page vide. Appuie sur « Modifier » pour écrire.</p> }
              @if (!editing()) {
                <div class="around">
                  <section class="lo-section" aria-labelledby="children">
                    <div class="lo-section-head"><h2 id="children">Sous-pages</h2>
                      @if (!n.archivedAt) { <button mat-stroked-button type="button" (click)="addChild(n)"><mat-icon svgIcon="add" />Ajouter une sous-page</button> }</div>
                    @if (n.children.length) {
                      <div class="lo-list">
                        @for (c of n.children; track c.id) {
                          <div class="lo-row"><a class="lo-row-main" [routerLink]="['/notes/page', c.id]"><span class="lead" aria-hidden="true">{{ c.icon ?? '📄' }}</span><span class="lo-row-title">{{ c.name }}</span></a></div>
                        }
                      </div>
                    }
                  </section>
                  @if (n.backlinks.length) {
                    <section class="lo-section" aria-labelledby="backlinks">
                      <h2 id="backlinks">Pages qui citent celle-ci</h2>
                      <div class="lo-list">
                        @for (b of n.backlinks; track b.id) {
                          <div class="lo-row"><a class="lo-row-main" [routerLink]="['/notes/page', b.id]"><span class="lead" aria-hidden="true">{{ b.icon ?? '📄' }}</span>
                            <span class="lo-row-text"><span class="lo-row-title">{{ b.name }}</span>@if (b.excerpt) { <span class="lo-row-sub">{{ b.excerpt }}</span> }</span></a></div>
                        }
                      </div>
                    </section>
                  }
                  @if (files().length) {
                    <section class="lo-section" aria-labelledby="files">
                      <h2 id="files">Fichiers</h2>
                      <div class="lo-list">
                        @for (f of files(); track f.id) {
                          <div class="lo-row"><button type="button" class="lo-row-main" (click)="openFile(f.id)"><mat-icon [svgIcon]="f.contentType === 'application/pdf' ? 'picture_as_pdf' : 'image'" />
                            <span class="lo-row-text"><span class="lo-row-title">{{ f.name }}</span><span class="lo-row-sub">{{ size(f.size) }}</span></span></button>
                            <button mat-icon-button type="button" (click)="removeFile(f)" [attr.aria-label]="'Supprimer ' + f.name" title="Supprimer"><mat-icon svgIcon="delete" /></button></div>
                        }
                      </div>
                    </section>
                  }
                  <p class="lo-muted dates">Créée {{ day(n.createdAt) }}, modifiée {{ day(n.updatedAt) }}</p>
                </div>
              }
            </section>
          }
        </div>
      </article>
    } @else if (!error()) { <app-skeleton variant="page" /> }
  `,
  styles: [`
    .note { display: flex; min-width: 0; flex-direction: column; gap: 12px; }
    .head { display: flex; align-items: center; gap: 4px; }
    .crumbs { display: flex; min-width: 0; flex: 1 1 auto; align-items: center; gap: 6px; overflow: hidden; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); white-space: nowrap; }
    .crumbs a { overflow: hidden; padding: 12px 0; color: inherit; text-overflow: ellipsis; }
    .is-favorite { color: var(--mat-sys-tertiary); }
    .conflict { display: flex; flex-direction: column; gap: 8px; }
    .columns { display: flex; align-items: flex-start; gap: 32px; }
    .write, .read { display: flex; min-width: 0; flex: 1 1 0; flex-direction: column; gap: 12px; }
    .note:not(.is-editing) .read { max-width: 720px; }
    .read h1 { margin: 0; font-size: 28px; font-weight: 600; line-height: 1.2; overflow-wrap: anywhere; }
    .fields { display: flex; gap: 8px; }
    .icon-field { flex: 0 0 84px; }
    .title-field { min-width: 0; flex: 1 1 auto; }
    .status { margin: 0; color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
    .status.is-error { color: var(--mat-sys-error); }
    .around { display: flex; flex-direction: column; gap: 20px; margin-top: 12px; padding-top: 20px; border-top: 1px solid var(--mat-sys-outline-variant); }
    .lead { flex: 0 0 28px; font-size: 19px; text-align: center; }
    .lo-row-title { overflow-wrap: anywhere; }
    a.lo-tag { text-decoration: none; }
    @media (max-width: 760px) { .crumbs a:first-child, .crumbs a:first-child + span { display: none; } }
  `],
})
export class NotePageComponent {
  private readonly api = inject(NotesApiService)
  private readonly router = inject(Router)
  private readonly route = inject(ActivatedRoute)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly confirm = inject(ConfirmService)
  private readonly offline = inject(OfflineService)
  private readonly usages = inject(UsagesService)
  readonly tasksOn = computed(() => !this.usages.off().has('tasks'))
  readonly handset = toSignal(inject(BreakpointObserver).observe(HANDSET_QUERY).pipe(map(state => state.matches)),
    { initialValue: globalThis.matchMedia?.(HANDSET_QUERY).matches ?? false })
  readonly editor = viewChild(NoteEditorComponent)

  readonly note = signal<NoteDto | null>(null)
  readonly text = signal<NoteText>({ title: '', content: '', icon: '', tags: [] })
  readonly status = signal<SaveStatus>('saved')
  readonly editing = signal(false)
  readonly preview = signal(false)
  readonly error = signal('')
  readonly tagText = signal('')
  readonly files = signal<NoteFileDto[]>([])
  /** The file being sent. */
  readonly sending = signal('')
  readonly size = fileSize
  readonly projects = signal<{ id: string, title: string }[]>([])
  private readonly pages = signal<NoteSummaryDto[]>([])
  private readonly message = signal('')
  private session: NoteSession | null = null

  readonly statusText = computed(() => this.status() === 'error' ? `Non enregistré : ${this.message()}` : STATUS[this.status()])
  readonly projectName = computed(() => this.tasksOn() ? this.projects().find(project => project.id === this.note()?.projectId)?.title ?? '' : '')
  readonly linkable = computed(() => this.pages().filter(page => page.id !== this.note()?.id))
  /** Titles of the linked pages: those the API gave, and those just chosen in the text. */
  readonly known = computed(() => {
    const links = this.note()?.links ?? []
    const ids = new Set(links.map(link => link.id))
    return [...links, ...this.pages().filter(page => !ids.has(page.id)).map(page => ({ id: page.id, name: page.name, icon: page.icon, isArchived: false }))]
  })

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe(params => void this.load(params.get('id')!))
    // Titles offered after « [[ », and shown for the links just written.
    effect(() => {
      this.api.changes()
      untracked(() => void this.api.list('active').then(pages => this.pages.set(pages)).catch(() => undefined))
    })
    effect(() => { if (this.tasksOn()) untracked(() => void this.api.projects().then(projects => this.projects.set(projects)).catch(() => undefined)) })
    effect(() => this.api.writing.set(this.editing()))
    // The network is back.
    effect(() => { if (this.offline.online()) untracked(() => { if (this.session?.status === 'offline') void this.session.flush() }) })
    const visibility = (): void => {
      if (!this.session) return
      if (document.visibilityState === 'hidden') { if (this.session.dirty) void this.session.flush() }
      else void this.session.refresh().catch(() => undefined)
    }
    document.addEventListener('visibilitychange', visibility)
    inject(DestroyRef).onDestroy(() => {
      document.removeEventListener('visibilitychange', visibility)
      this.session?.close()
      this.session = null
      this.api.writing.set(false)
    })
  }

  day(iso: string): string { return noteDay(iso, parisToday()) }

  edit(change: Partial<NoteText>): void { this.session?.edit(change) }

  writeTags(value: string): void {
    this.tagText.set(value)
    this.edit({ tags: parseTags(value) })
  }

  /** Pictures and PDF chosen, pasted or dropped: stored one by one, each then gets its line where the cursor is. */
  async attach(files: File[]): Promise<void> {
    const note = this.note()
    if (!note) return
    for (const file of files) {
      const refusal = fileRefusal(file)
      if (refusal) { this.snack.open(refusal, undefined, { duration: 6000 }); continue }
      this.sending.set(file.name || 'l’image')
      try {
        const stored = await this.api.addFile(note.id, file)
        if (this.note()?.id !== note.id) return
        this.files.update(known => [...known, stored])
        const line = fileLine(stored)
        const editor = this.editor()
        if (editor) editor.insert(line)
        else this.edit({ content: `${this.text().content.trimEnd()}\n\n${line}\n`.trimStart() })
      } catch (error) { this.snack.open(isOffline(error) ? 'Pas de réseau : ajoute ce fichier plus tard.' : apiErrorMessage(error), undefined, { duration: 6000 }) }
      finally { this.sending.set('') }
    }
  }

  async openFile(id: string): Promise<void> {
    // Opened before the download so that Safari keeps it as a user action.
    const tab = globalThis.open('', '_blank')
    try {
      const url = URL.createObjectURL(await this.api.file(id))
      if (tab) tab.location.href = url
      else globalThis.location.assign(url)
      setTimeout(() => URL.revokeObjectURL(url), 60_000)
    } catch (error) { tab?.close(); this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 }) }
  }

  async removeFile(file: NoteFileDto): Promise<void> {
    const shown = this.text().content.includes(file.path) ? ' Le texte de cette page l’affiche encore.' : ''
    if (!await this.confirm.ask({ message: `Supprimer définitivement « ${file.name} » ?${shown}`, confirmLabel: 'Supprimer', danger: true })) return
    await this.run(async () => {
      await this.api.deleteFile(file.id)
      this.files.update(files => files.filter(other => other.id !== file.id))
    })
  }

  tick(line: number): void {
    this.edit({ content: toggleTask(this.text().content, line) })
    void this.session?.flush()
  }

  toggleEdit(): void {
    if (this.editing()) void this.session?.flush()
    this.startEditing(!this.editing())
  }

  async resolve(choice: Choice): Promise<void> {
    await this.session?.resolve(choice)
    this.tagText.set(this.text().tags.join(', '))
  }

  open(id: string): void { void this.router.navigate(['/notes/page', id]) }

  /** A link to a missing page: it is created at the first level, and every page that waited for it links to it. */
  async create(title: string): Promise<void> {
    await this.session?.flush()
    await this.run(async () => this.write(await this.api.create({ title })))
  }

  async addChild(note: NoteDto): Promise<void> { await this.run(async () => this.write(await this.api.create({ title: '', parentId: note.id }))) }

  async favorite(note: NoteDto): Promise<void> { await this.keeping(() => this.api.favorite(note.id, !note.isFavorite)) }

  async setProject(note: NoteDto, projectId: string | null): Promise<void> { await this.keeping(() => this.api.project(note.id, projectId)) }

  async move(note: NoteDto): Promise<void> {
    const place = await askNotePlace(this.dialog, { id: note.id, name: note.name, parentId: note.parentId, inbox: note.isInbox, notes: this.pages() })
    if (place) await this.keeping(() => this.api.move(note.id, place.parentId))
  }

  async archive(note: NoteDto): Promise<void> {
    await this.session?.flush()
    await this.keeping(() => this.api.archive(note.id))
    if (!this.note()?.archivedAt) return
    this.startEditing(false)
    this.snack.open(note.children.length ? 'Page archivée avec ses sous-pages' : 'Page archivée', 'Annuler', { duration: 6000 })
      .onAction().subscribe(() => void this.restore(note))
  }

  async restore(note: NoteDto): Promise<void> {
    await this.run(async () => {
      const restored = await this.api.restore(note.id)
      if (this.note()?.id === restored.id) this.session?.keepPlace(restored)
    })
  }

  async remove(note: NoteDto): Promise<void> {
    const more = note.children.length ? ' Ses sous-pages seront supprimées aussi.' : ''
    if (!await this.confirm.ask({ message: `Supprimer définitivement « ${note.name} » ?${more} Cette page ne pourra pas revenir.`, confirmLabel: 'Supprimer', danger: true })) return
    await this.run(async () => {
      await this.api.delete(note.id)
      this.offline.keepDraft(draftKey(note.id), null)
      await this.router.navigate(['/notes'])
    })
  }

  private async load(id: string): Promise<void> {
    this.session?.close()
    this.session = null
    this.note.set(null)
    this.error.set('')
    this.preview.set(false)
    this.editing.set(false)
    await this.run(async () => {
      const note = await this.api.read(id)
      if (this.route.snapshot.paramMap.get('id') !== id) return
      const session: NoteSession = new NoteSession(note, {
        save: (text, version) => this.api.save(id, text, version),
        read: () => this.api.read(id),
        failure: saveFailure,
        keepDraft: draft => this.offline.keepDraft(draftKey(id), draft),
        changed: () => { if (this.session === session) this.show(session) },
      }, this.offline.draft<NoteDraft>(draftKey(id)))
      this.session = session
      this.show(session)
      this.tagText.set(session.text.tags.join(', '))
      this.startEditing(!note.archivedAt && (session.dirty || this.route.snapshot.queryParamMap.has('edit')))
      if (note.wantsLinkTitle) this.waitForTitle(session, 0)
    })
  }

  private show(session: NoteSession): void {
    // A file just added is not in the page the API last answered.
    if (session.note !== this.note()) this.files.set(session.note.files)
    this.note.set(session.note)
    this.text.set(session.text)
    this.status.set(session.status)
    this.message.set(session.message)
  }

  /** The title of a lone link arrives a moment after the note (ADR 0046). */
  private waitForTitle(session: NoteSession, tries: number): void {
    setTimeout(() => {
      if (this.session !== session || !session.note.wantsLinkTitle || tries > 6) return
      void session.refresh().catch(() => undefined).then(() => {
        if (session.note.wantsLinkTitle) this.waitForTitle(session, tries + 1)
        else this.api.changes.update(count => count + 1)
      })
    }, 1500)
  }

  private startEditing(on: boolean): void {
    this.editing.set(on)
    this.preview.set(false)
    if (on) this.tagText.set(this.text().tags.join(', '))
    // The address no longer asks to write: coming back shows the page.
    if (this.route.snapshot.queryParamMap.has('edit')) void this.router.navigate([], { relativeTo: this.route, queryParams: {}, replaceUrl: true })
  }

  private write(note: NoteDto): void { void this.router.navigate(['/notes/page', note.id], { queryParams: { edit: 1 } }) }

  /** A change that leaves the text alone: what is being written stays. */
  private async keeping(call: () => Promise<NoteDto>): Promise<void> {
    await this.run(async () => { this.session?.keepPlace(await call()) })
  }

  private async run(action: () => Promise<void>): Promise<void> {
    try { await action(); this.error.set('') } catch (error) { this.error.set(apiErrorMessage(error)) }
  }
}

const draftKey = (id: string): string => `note.${id}`
