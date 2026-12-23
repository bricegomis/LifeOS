import type { Routes } from '@angular/router'
import { NotePageComponent } from './note-page.component'
import { NotesPageComponent } from './notes-page.component'

/** Notes module (ADR 0046): the list, with the page opened beside it on the computer and in its place on the phone. */
export const NOTES_ROUTES: Routes = [
  { path: '', component: NotesPageComponent, children: [{ path: 'page/:id', component: NotePageComponent }] },
]
