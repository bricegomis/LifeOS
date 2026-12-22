import { Component, inject, signal } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { DOCUMENT_ACCEPT, DOCUMENT_FORMATS, DOCUMENT_TYPES, fileIcon, fileLabel, isAcceptedFile, sizeLabel } from './document-rules'
import { HealthApiService } from './health-api.service'
import type { HealthDocumentDto, HealthDocumentType } from './health.models'

export interface DocumentDialogData { document: HealthDocumentDto | null, today: string, type?: HealthDocumentType }


/**
 * Creates or edits a health document (ADR 0018): type, title, date, doctor or laboratory, notes and
 * its files (photos taken or chosen, PDF, text, office documents, archives). A document always keeps at
 * least one file; a new one is sent with its files in one request. Files are stored encrypted; nothing is read from them.
 */
@Component({
  selector: 'app-document-dialog',
  standalone: true,
  imports: [EditorFrameComponent, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule],
  template: `
    <app-editor-frame [heading]="data.document ? 'Modifier le document' : 'Ajouter un document'" formId="document-form" [busy]="busy()" [dirty]="dirty()"
      [busyLabel]="busyLabel()" [progress]="progress()"
      [error]="error()" [dangerLabel]="data.document ? 'Supprimer le document' : ''" dangerIcon="delete" (danger)="remove()">
      <form id="document-form" class="lo-form" (ngSubmit)="save()" (input)="dirty.set(true)">
        <div class="lo-field-group">
          <span class="lo-field-label">Type</span>
          <div class="lo-chips" role="group" aria-label="Type de document">
            @for (t of types; track t.code) {
              <button type="button" class="lo-filter-chip" [class.is-on]="type === t.code" [attr.aria-pressed]="type === t.code" (click)="type = t.code; dirty.set(true)">
                @if (type === t.code) { <mat-icon svgIcon="check" /> }{{ t.label }}</button>
            }
          </div>
        </div>
        <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Titre</mat-label>
          <input matInput name="title" required maxlength="200" placeholder="Ex. Bilan sanguin annuel" [(ngModel)]="title" /></mat-form-field>
        <div class="lo-form-row">
          <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Date</mat-label>
            <input matInput type="date" name="day" required [max]="data.today" [(ngModel)]="day" /></mat-form-field>
          <mat-form-field appearance="outline" subscriptSizing="dynamic"><mat-label>Médecin ou laboratoire</mat-label>
            <input matInput name="who" maxlength="200" [(ngModel)]="who" /></mat-form-field>
        </div>

        <div class="lo-field-group">
          <span class="lo-field-label">Fichiers</span>
          <div class="drop">
            <mat-icon svgIcon="upload_file" />
            <span>Ajoute au moins un fichier : {{ formats }}. Ils sont chiffrés sur le serveur.</span>
            <div class="drop-actions">
              <label mat-stroked-button class="picker"><mat-icon svgIcon="photo_camera" />Prendre une photo
                <input class="sr-only" type="file" accept="image/*" capture="environment" (change)="pick($event)" /></label>
              <label mat-stroked-button class="picker"><mat-icon svgIcon="attach_file" />Choisir des fichiers
                <input class="sr-only" type="file" [accept]="accepted" multiple (change)="pick($event)" /></label>
            </div>
          </div>
          @if (kept().length || added().length) {
            <div class="lo-card files">
              @for (f of kept(); track f.id; let i = $index) {
                <div class="file"><mat-icon [svgIcon]="icon(f.contentType)" /><span class="file-name">{{ label(f, i) }}</span>
                  <button mat-icon-button type="button" (click)="drop(f.id)" [attr.aria-label]="'Retirer ' + label(f, i)" title="Retirer"><mat-icon svgIcon="delete" /></button></div>
              }
              @for (f of added(); track $index) {
                <div class="file"><mat-icon [svgIcon]="icon(f.type)" /><span class="file-name">{{ f.name }} · {{ size(f.size) }} · à envoyer</span>
                  <button mat-icon-button type="button" (click)="unpick($index)" [attr.aria-label]="'Retirer ' + f.name" title="Retirer"><mat-icon svgIcon="delete" /></button></div>
              }
            </div>
          }
        </div>
        <mat-form-field appearance="outline"><mat-label>Notes</mat-label>
          <textarea matInput name="notes" rows="3" maxlength="4000" [(ngModel)]="notes"></textarea></mat-form-field>
      </form>
    </app-editor-frame>
  `,
  styles: [`
    .drop { display: flex; flex-direction: column; align-items: center; gap: 8px; padding: 20px 16px; border: 2px dashed var(--mat-sys-outline-variant);
      border-radius: 16px; text-align: center; color: var(--mat-sys-on-surface-variant); }
    .drop-actions { display: flex; flex-wrap: wrap; justify-content: center; gap: 8px; }
    .picker { cursor: pointer; }
    .files { margin-top: 8px; }
    .file { display: flex; align-items: center; gap: 12px; padding: 4px 4px 4px 16px; }
    .file + .file { border-top: 1px solid var(--mat-sys-outline-variant); }
    .file-name { flex: 1 1 auto; min-width: 0; overflow-wrap: anywhere; }
  `],
})
export class DocumentDialogComponent {
  private readonly api = inject(HealthApiService)
  private readonly ref = inject<MatDialogRef<DocumentDialogComponent, string>>(MatDialogRef)
  readonly data = inject<DocumentDialogData>(MAT_DIALOG_DATA)
  readonly types = DOCUMENT_TYPES
  readonly accepted = DOCUMENT_ACCEPT
  readonly formats = DOCUMENT_FORMATS
  readonly icon = fileIcon
  readonly busy = signal(false)
  readonly error = signal('')
  readonly dirty = signal(false)
  readonly busyLabel = signal('')
  readonly progress = signal<number | null>(null)
  readonly kept = signal(this.data.document?.files ?? [])
  readonly added = signal<File[]>([])
  readonly label = fileLabel
  readonly size = sizeLabel
  type: HealthDocumentType = this.data.document?.type ?? this.data.type ?? 'resultat'
  title = this.data.document?.title ?? ''
  day = this.data.document?.day ?? this.data.today
  who = this.data.document?.who ?? ''
  notes = this.data.document?.notes ?? ''

  pick(event: Event): void {
    const input = event.target as HTMLInputElement
    const files = [...(input.files ?? [])]
    input.value = ''
    const wrong = files.find(f => !isAcceptedFile(f.name, f.type))
    if (wrong) { this.error.set(`« ${wrong.name} » : format non accepté (${DOCUMENT_FORMATS}).`); return }
    this.error.set('')
    this.added.update(list => [...list, ...files])
    this.dirty.set(true)
  }

  unpick(index: number): void { this.added.update(list => list.filter((_, i) => i !== index)) }
  drop(fileId: string): void { this.kept.update(list => list.filter(f => f.id !== fileId)); this.dirty.set(true) }

  async save(): Promise<void> {
    if (this.busy()) return
    if (!this.title.trim()) { this.error.set('Le titre est obligatoire.'); return }
    if (!this.kept().length && !this.added().length) { this.error.set('Ajoute au moins un fichier au document.'); return }
    this.busy.set(true); this.error.set('')
    const files = this.added()
    const total = files.reduce((sum, f) => sum + f.size, 0)
    this.busyLabel.set(files.length ? 'Préparation des fichiers…' : 'Enregistrement…')
    this.progress.set(null)
    const request = { type: this.type, title: this.title.trim(), day: this.day || null, who: this.who.trim() || null, notes: this.notes.trim() || null }
    try {
      const existing = this.data.document
      if (!existing) {
        const doc = await firstValueFrom(this.api.createDocumentWithFiles(request, files, (sent, size) => this.sending(sent, size)))
        this.ref.close(`created:${doc.id}`)
        return
      }
      const doc = await firstValueFrom(this.api.updateDocument(existing.id, request))
      // New files first, so that a refused one never leaves the document without any file.
      // Files go one by one: the bar follows the bytes sent over all of them (reduced photos weigh less than counted).
      let done = 0
      for (const file of files) {
        await firstValueFrom(this.api.addDocumentFile(doc.id, file, (sent, size) => this.sending(done + sent * file.size / size, total)))
        done += file.size
        this.added.update(list => list.slice(1))
      }
      this.busyLabel.set('Enregistrement…'); this.progress.set(null)
      for (const f of doc.files.filter(f => !this.kept().some(k => k.id === f.id))) await firstValueFrom(this.api.removeDocumentFile(doc.id, f.id))
      this.ref.close('Document enregistré')
    } catch (error) { this.error.set(apiErrorMessage(error)); this.busy.set(false); this.busyLabel.set('') }
  }

  /** Bar and label while bytes go out; once all are sent the server still encrypts and stores them. */
  private sending(sent: number, total: number): void {
    const percent = total ? Math.min(100, Math.round(sent * 100 / total)) : 100
    this.progress.set(percent)
    this.busyLabel.set(percent >= 100 ? 'Chiffrement et enregistrement sur le serveur…' : `Envoi des fichiers… ${percent} % (${sizeLabel(sent)} sur ${sizeLabel(total)})`)
  }

  async remove(): Promise<void> {
    if (!this.data.document) return
    this.busy.set(true)
    try { await firstValueFrom(this.api.removeDocument(this.data.document.id)); this.ref.close('Document supprimé') }
    catch (error) { this.error.set(apiErrorMessage(error)); this.busy.set(false) }
  }
}
