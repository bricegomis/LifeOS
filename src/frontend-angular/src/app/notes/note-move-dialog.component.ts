import { Component, inject } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule, type MatDialogRef } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { firstValueFrom } from 'rxjs'
import type { NoteSummaryDto } from './notes.models'
import { moveTargets } from './note-tree'

export interface NoteMoveData { id: string, name: string, parentId: string | null, inbox: boolean, notes: NoteSummaryDto[] }

/** « Ranger « X » dans… » (ADR 0046): the first level or a page; the page itself and its subpages are not offered. */
@Component({
  selector: 'app-note-move-dialog',
  standalone: true,
  imports: [MatButtonModule, MatDialogModule, MatIconModule],
  template: `
    <h2 mat-dialog-title>Ranger « {{ data.name }} » dans…</h2>
    <mat-dialog-content>
      <p class="lo-muted">Ses sous-pages et ses liens la suivent.</p>
      <div class="targets">
        <button type="button" class="target" [mat-dialog-close]="{ parentId: null }" [disabled]="here(null)" cdkFocusInitial>
          <mat-icon svgIcon="home" /><span>Premier niveau{{ here(null) ? ' (sa place actuelle)' : '' }}</span></button>
        @for (row of rows; track row.note.id) {
          <button type="button" class="target" [style.padding-left.px]="12 + row.depth * 20" [mat-dialog-close]="{ parentId: row.note.id }" [disabled]="here(row.note.id)">
            @if (row.note.icon) { <span class="icon" aria-hidden="true">{{ row.note.icon }}</span> } @else { <mat-icon svgIcon="notes" /> }
            <span>{{ row.note.name }}{{ here(row.note.id) ? ' (sa place actuelle)' : '' }}</span></button>
        }
      </div>
    </mat-dialog-content>
    <mat-dialog-actions align="end"><button mat-button type="button" mat-dialog-close>Annuler</button></mat-dialog-actions>
  `,
  styles: [`
    .targets { display: flex; flex-direction: column; margin-top: 8px; }
    .target {
      display: flex; min-height: 44px; align-items: center; gap: 10px; padding: 0 12px; border: 0; border-radius: 8px; background: transparent;
      color: var(--mat-sys-on-surface); font: var(--mat-sys-body-large); text-align: left; overflow-wrap: anywhere;
    }
    .target:not(:disabled):hover { background: var(--mat-sys-surface-container-highest); }
    .target:disabled { color: var(--mat-sys-on-surface-variant); }
    .target mat-icon { flex: 0 0 24px; color: var(--mat-sys-on-surface-variant); }
    .icon { flex: 0 0 24px; font-size: 18px; text-align: center; }
  `],
})
export class NoteMoveDialogComponent {
  readonly data = inject<NoteMoveData>(MAT_DIALOG_DATA)
  readonly rows = moveTargets(this.data.notes, this.data.id)

  /** Where the page already is; a note « À trier » may still be put at the first level. */
  here(parentId: string | null): boolean { return !this.data.inbox && this.data.parentId === parentId }
}

/** The chosen parent (null: first level), or undefined when closed. */
export async function askNotePlace(dialog: MatDialog, data: NoteMoveData): Promise<{ parentId: string | null } | undefined> {
  const ref: MatDialogRef<NoteMoveDialogComponent, { parentId: string | null } | ''> = dialog.open(NoteMoveDialogComponent, {
    data, width: '480px', maxWidth: 'calc(100vw - 32px)', maxHeight: '80dvh',
  })
  return (await firstValueFrom(ref.afterClosed())) || undefined
}
