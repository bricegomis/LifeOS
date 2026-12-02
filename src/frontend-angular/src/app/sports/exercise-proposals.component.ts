import { Component, inject, input, output, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MAT_DIALOG_DATA, MatDialog, MatDialogRef } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { EditorFrameComponent } from '@/app/shared/ui/editor-frame.component'
import { CatalogPhotoComponent } from './catalog-photo.component'
import { ExerciseImageComponent } from './exercise-image.component'
import { proposalEffect, proposalTarget } from './exercise-muscles'
import { SportsApiService } from './sports-api.service'
import type { ExerciseProposalDto, ExerciseProposalLineDto } from './sports.models'

/** The picture of a proposed exercise: the library photo, or the catalogue's first photo. */
@Component({
  selector: 'app-proposal-thumb',
  standalone: true,
  imports: [CatalogPhotoComponent, ExerciseImageComponent],
  template: `
    @if (line().exerciseId; as id) {
      <app-exercise-image [exerciseId]="id" [hasImage]="line().hasImage" [size]="size()" [alt]="line().name" />
    } @else {
      <app-catalog-photo [catalogId]="line().catalogId ?? ''" [count]="line().photos" [size]="size()" [alt]="line().name" />
    }
  `,
})
export class ProposalThumbComponent {
  readonly line = input.required<ExerciseProposalLineDto>()
  readonly size = input(52)
}

type ProposalAnswer = 'accept' | 'refuse'

/** The detail of a proposal: each exercise with its target and why, the warning; Accepter or Refuser. */
@Component({
  selector: 'app-exercise-proposal-dialog',
  standalone: true,
  imports: [EditorFrameComponent, MatButtonModule, MatIconModule, ProposalThumbComponent, RouterLink],
  template: `
    <app-editor-frame [heading]="proposal.title" cancelLabel="Fermer">
      <p class="lo-muted">{{ proposal.reason }}</p>
      <div class="lines">
        @for (line of proposal.lines; track $index) {
          <div class="line">
            <app-proposal-thumb [line]="line" />
            <div class="text">
              <strong>{{ line.name }}</strong>
              @if (line.catalogId) { <span class="lo-tag">Catalogue</span> }
              @if (line.atGym && !line.atHome) { <span class="lo-tag">Salle</span> }
              <span class="lo-muted">{{ target(line) }}</span>
              @if (line.why) { <span class="why">{{ line.why }}</span> }
            </div>
            @if (line.exerciseId) {
              <a mat-icon-button [routerLink]="['/sports/exercise', line.exerciseId]" (click)="ref.close()" aria-label="Voir la fiche"><mat-icon svgIcon="chevron_right" /></a>
            } @else if (line.catalogId) {
              <a mat-icon-button [routerLink]="['/sports/catalog', line.catalogId]" (click)="ref.close()" aria-label="Voir la fiche"><mat-icon svgIcon="chevron_right" /></a>
            }
          </div>
        }
      </div>
      @if (proposal.warning) { <p class="lo-notice warn"><mat-icon svgIcon="warning" />{{ proposal.warning }}</p> }
      <p class="lo-help">{{ effect }}</p>
      <div class="actions">
        <button mat-button type="button" (click)="ref.close('refuse')">Refuser</button>
        <button mat-flat-button type="button" (click)="ref.close('accept')"><mat-icon svgIcon="check" />Accepter</button>
      </div>
    </app-editor-frame>
  `,
  styles: [`
    .lines { display: flex; flex-direction: column; }
    .line { display: flex; gap: 12px; align-items: flex-start; padding: 10px 0; }
    .line + .line { border-top: 1px solid var(--mat-sys-outline-variant); }
    .text { flex: 1; display: flex; flex-direction: column; gap: 2px; min-width: 0; }
    .text .lo-tag { align-self: flex-start; }
    .why { font: var(--mat-sys-body-small); color: var(--mat-sys-on-surface-variant); }
    .warn { display: flex; gap: 8px; align-items: flex-start; }
    .actions { display: flex; justify-content: flex-end; gap: 8px; margin-top: 8px; }
  `],
})
export class ExerciseProposalDialogComponent {
  readonly ref = inject<MatDialogRef<ExerciseProposalDialogComponent, ProposalAnswer>>(MatDialogRef)
  readonly proposal = inject<ExerciseProposalDto>(MAT_DIALOG_DATA)
  readonly target = proposalTarget
  readonly effect = proposalEffect(this.proposal)
}

/**
 * Claude's proposals (ADR 0028): one card per proposal with its reason, its exercises' pictures and what accepting
 * does. Accepting creates the routine or adds the exercises (catalogue ones are copied first) and opens the routine;
 * refusing deletes the proposal. Nothing changes without an answer.
 */
@Component({
  selector: 'app-exercise-proposals',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, ProposalThumbComponent],
  template: `
    <p class="lo-help">Claude propose ; rien ne change tant que tu n’as pas accepté.</p>
    @for (p of proposals(); track p.id) {
      <article class="lo-panel card">
        <header>
          <span class="badge"><mat-icon svgIcon="fitness_center" /></span>
          <div><h3>{{ p.title }}</h3><p class="lo-muted">{{ p.reason }}</p></div>
        </header>
        <div class="strip">@for (line of p.lines; track $index) { <app-proposal-thumb [line]="line" /> }</div>
        @if (p.warning) { <p class="lo-notice warn"><mat-icon svgIcon="warning" />{{ p.warning }}</p> }
        <p class="lo-help">{{ effect(p) }}</p>
        <div class="actions">
          <button mat-stroked-button type="button" [disabled]="busy() === p.id" (click)="open(p)">Voir le détail</button>
          <button mat-flat-button type="button" [disabled]="busy() === p.id" (click)="accept(p)"><mat-icon svgIcon="check" />Accepter</button>
          <button mat-button type="button" [disabled]="busy() === p.id" (click)="refuse(p)">Refuser</button>
        </div>
      </article>
    } @empty {
      <p class="lo-empty">Aucune proposition. Demande à Claude, par exemple « que travailler après mes séances de la semaine ? » ou « j’ai mal à l’épaule droite, que faire ? ».</p>
    }
  `,
  styles: [`
    .card { display: flex; flex-direction: column; gap: 8px; margin-bottom: 12px; }
    header { display: flex; gap: 12px; align-items: flex-start; }
    header h3 { margin: 0; font: var(--mat-sys-title-medium); }
    header p { margin: 4px 0 0; }
    .badge { display: grid; place-items: center; width: 40px; height: 40px; flex: none; border-radius: 12px;
      background: var(--mat-sys-tertiary-container); color: var(--mat-sys-on-tertiary-container); }
    .strip { display: flex; gap: 6px; overflow-x: auto; scrollbar-width: none; }
    .warn { display: flex; gap: 8px; align-items: flex-start; }
    .lo-help { margin: 0; }
    .actions { display: flex; flex-wrap: wrap; gap: 8px; }
  `],
})
export class ExerciseProposalsComponent {
  private readonly api = inject(SportsApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  readonly proposals = input.required<ExerciseProposalDto[]>()
  /** A proposal was answered: the page drops it from its list. */
  readonly answered = output<string>()
  readonly busy = signal<string | null>(null)
  readonly effect = proposalEffect

  async open(p: ExerciseProposalDto): Promise<void> {
    const answer = await firstValueFrom(openEditor<ExerciseProposalDialogComponent, ExerciseProposalDto, ProposalAnswer>(
      this.dialog, ExerciseProposalDialogComponent, p).afterClosed())
    if (answer === 'accept') await this.accept(p)
    else if (answer === 'refuse') await this.refuse(p)
  }

  async accept(p: ExerciseProposalDto): Promise<void> {
    this.busy.set(p.id)
    try {
      const report = await firstValueFrom(this.api.acceptExerciseProposal(p.id))
      this.answered.emit(p.id)
      this.snack.open(p.routineId ? `Ajouté à « ${report.routine.name} »` : `Routine « ${report.routine.name} » créée`, undefined, { duration: 4000 })
      await this.router.navigate(['/sports/routine', report.routine.id])
    } catch (error) {
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.busy.set(null)
    }
  }

  async refuse(p: ExerciseProposalDto): Promise<void> {
    this.busy.set(p.id)
    try {
      await firstValueFrom(this.api.refuseExerciseProposal(p.id))
      this.answered.emit(p.id)
      this.snack.open('Proposition refusée', undefined, { duration: 4000 })
    } catch (error) {
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    } finally {
      this.busy.set(null)
    }
  }
}
