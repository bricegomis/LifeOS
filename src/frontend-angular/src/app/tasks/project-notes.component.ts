import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage, LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { UsagesService } from '@/app/core/usages/usages.service'

interface ProjectNote { id: string, name: string, icon: string | null, excerpt: string | null }

/** The user's own notes attached to a project (ADR 0046), read from the Notes endpoints; nothing when that usage is off. */
@Component({
  selector: 'app-project-notes',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink],
  template: `
    @if (on() && !failed()) {
      <section class="lo-section" aria-labelledby="project-notes">
        <div class="lo-section-head"><h2 id="project-notes">Notes</h2><span class="lo-muted count">{{ notes().length }}</span>
          <button mat-stroked-button type="button" (click)="add()"><mat-icon svgIcon="add" />Ajouter une note</button></div>
        @if (notes().length) {
          <div class="lo-list">
            @for (note of notes(); track note.id) {
              <div class="lo-row"><a class="lo-row-main" [routerLink]="['/notes/page', note.id]">
                @if (note.icon) { <span class="icon" aria-hidden="true">{{ note.icon }}</span> } @else { <mat-icon svgIcon="notes" /> }
                <span class="lo-row-text"><span class="lo-row-title">{{ note.name }}</span>@if (note.excerpt) { <span class="lo-row-sub">{{ note.excerpt }}</span> }</span></a></div>
            }
          </div>
        } @else { <p class="lo-muted">Aucune note. Toi seul vois celles que tu rattaches ici.</p> }
      </section>
    }
  `,
  styles: [`
    .count { margin-right: auto; }
    .icon { flex: 0 0 24px; font-size: 19px; text-align: center; }
    .lo-row-text { overflow-wrap: anywhere; }
  `],
})
export class ProjectNotesComponent {
  private readonly api = inject(LifeosApiService)
  private readonly router = inject(Router)
  private readonly snack = inject(MatSnackBar)
  private readonly usages = inject(UsagesService)
  readonly projectId = input.required<string>()
  readonly on = computed(() => !this.usages.off().has('notes'))
  readonly notes = signal<ProjectNote[]>([])
  readonly failed = signal(false)

  constructor() {
    effect(() => {
      const id = this.projectId()
      if (this.on()) untracked(() => void this.load(id))
    })
  }

  async add(): Promise<void> {
    try {
      const note = await firstValueFrom(this.api.post<ProjectNote>('/notes/pages', { title: '', projectId: this.projectId() }))
      await this.router.navigate(['/notes/page', note.id], { queryParams: { edit: 1 } })
    } catch (error) { this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 }) }
  }

  private async load(projectId: string): Promise<void> {
    try {
      const notes = await firstValueFrom(this.api.get<ProjectNote[]>('/notes/pages', { projectId }))
      if (projectId === this.projectId()) this.notes.set(notes)
      this.failed.set(false)
    } catch { this.failed.set(true) }
  }
}
