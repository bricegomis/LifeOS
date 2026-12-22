import { Component, inject } from '@angular/core'
import { MAT_DIALOG_DATA, type MatDialog, type MatDialogRef } from '@angular/material/dialog'
import type { Release } from '@/app/core/release-notes/release-notes'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'

const DAY = new Intl.DateTimeFormat('fr-FR', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' })

/** The « Nouveautés » window: the releases given, newest first. */
@Component({
  selector: 'app-release-notes-dialog',
  standalone: true,
  imports: [EditorFrameComponent],
  template: `
    <app-editor-frame heading="Nouveautés" cancelLabel="Fermer">
      @for (release of releases; track release.id) {
        <section>
          <h3>{{ day(release.date) }}</h3>
          <ul>@for (item of release.items; track item) { <li>{{ item }}</li> }</ul>
        </section>
      }
    </app-editor-frame>
  `,
  styles: [`
    h3 { margin: 0 0 8px; font: var(--mat-sys-title-small); color: var(--mat-sys-on-surface-variant); }
    ul { display: flex; flex-direction: column; gap: 8px; margin: 0; padding-left: 20px; }
  `],
})
export class ReleaseNotesDialogComponent {
  readonly releases = inject<Release[]>(MAT_DIALOG_DATA)

  day(date: string): string { return DAY.format(new Date(date)) }
}

export function openReleaseNotes(dialog: MatDialog, releases: Release[]): MatDialogRef<ReleaseNotesDialogComponent> {
  return openEditor<ReleaseNotesDialogComponent, Release[]>(dialog, ReleaseNotesDialogComponent, releases)
}
