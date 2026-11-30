import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { sizeLabel } from './document-rules'
import { GenotypeFileDialogComponent } from './genotype-file-dialog.component'
import { apoeSummary, genotypeLabel, variantGroups, variantReading } from './genotype-rules'
import { HealthApiService } from './health-api.service'
import type { GenotypeDto, GenotypeSourceDto } from './health.models'
import { dateLabel } from './marker-rules'
import { VariantDialogComponent, type VariantDialogData } from './variant-dialog.component'

/** The Génotype tab of Analyses (ADR 0026): the genotype file, ApoE, and the followed variants by group. */
@Component({
  selector: 'app-genotype-tab',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink, SkeletonComponent],
  template: `
    @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
    @if (genotype(); as g) {
      <div class="head-actions"><button mat-stroked-button type="button" (click)="add()"><mat-icon svgIcon="add" />Suivre un variant</button></div>
      <section class="lo-card file" aria-label="Fichier de génotype">
        <mat-icon svgIcon="description" class="file-icon" />
        <span class="file-text">
          @if (g.source; as s) {
            <strong>{{ s.documentTitle }} · {{ s.fileName ?? 'fichier.txt' }}</strong>
            <span class="lo-muted">{{ size(s.size) }} · {{ g.variants.length }} variant{{ g.variants.length > 1 ? 's' : '' }} suivi{{ g.variants.length > 1 ? 's' : '' }}{{ lastRead() ? ', relus le ' + lastRead() : '' }}{{ notFound() ? ' · ' + notFound() + ' absent' + (notFound() > 1 ? 's' : '') + ' du fichier' : '' }}</span>
          } @else {
            <strong>Aucun fichier de génotype</strong>
            <span class="lo-muted">Ajoute ton export SelfDecode (.txt) dans Documents, puis choisis-le ici.</span>
          }
        </span>
        <span class="file-actions">
          @if (g.source) { <button mat-stroked-button type="button" (click)="reread()" [disabled]="busy()"><mat-icon svgIcon="sync" />Relire dans le fichier</button> }
          <button mat-button type="button" (click)="chooseFile(g.source)">{{ g.source ? 'Changer de fichier' : 'Choisir le fichier' }}</button>
        </span>
      </section>
      @if (hasApoe()) {
        <section class="lo-card apoe" aria-label="ApoE">
          <span class="apoe-badge" aria-hidden="true">{{ apoe().short }}</span>
          <span class="file-text"><strong>ApoE : {{ apoe().label }}</strong>
            <span class="lo-muted">Calculé à partir de rs429358 ({{ g.apoE.rs429358 ?? 'non lu' }}) et rs7412 ({{ g.apoE.rs7412 ?? 'non lu' }}).</span></span>
          <span [class]="'lo-tag ' + apoe().tag">{{ apoe().tagLabel }}</span>
        </section>
      }
      @for (group of groups(); track group.name) {
        <section class="lo-section">
          <div class="lo-section-head"><h2>{{ group.name }}</h2><span class="lo-muted">{{ group.variants.length }} variant{{ group.variants.length > 1 ? 's' : '' }}</span></div>
          <div class="lo-card">
            @for (v of group.variants; track v.id) {
              <a class="row" [routerLink]="['/health/variant', v.id]" [attr.aria-label]="'Ouvrir ' + v.name">
                <span class="gt">{{ gt(v) }}</span>
                <span class="row-text"><strong>{{ v.name }}</strong><span class="lo-muted">{{ v.gene ? v.gene + ' · ' : '' }}{{ v.rsid }}{{ v.markerIds.length ? ' · ' + v.markerIds.length + ' marqueur' + (v.markerIds.length > 1 ? 's' : '') + ' lié' + (v.markerIds.length > 1 ? 's' : '') : '' }}</span></span>
                <span [class]="'lo-tag ' + reading(v).tag">{{ reading(v).label }}</span>
                <mat-icon svgIcon="chevron_right" class="chevron" />
              </a>
            }
          </div>
        </section>
      } @empty {
        <p class="lo-empty">Aucun variant suivi. Demande à Claude de te proposer une liste de base, ou ajoute un rsID toi-même.</p>
      }
      <p class="lo-muted note">Informatif, ne remplace pas l’avis d’un médecin. Un génotype ne change pas : il n’y a rien à refaire.</p>
    } @else if (!error()) { <app-skeleton /> }
  `,
  styles: [`
    :host { display: flex; flex-direction: column; gap: 16px; }
    .head-actions { display: flex; }
    .file, .apoe { display: flex; flex-wrap: wrap; align-items: center; gap: 12px 16px; padding: 16px; }
    .file-icon { color: var(--mat-sys-primary); }
    .file-text { display: flex; min-width: 0; flex: 1 1 240px; flex-direction: column; }
    .file-actions { display: flex; flex-wrap: wrap; gap: 8px; }
    .apoe-badge { display: inline-flex; align-items: center; justify-content: center; width: 56px; height: 56px; border-radius: 28px;
      background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); font: var(--mat-sys-title-medium); }
    .row { display: flex; align-items: center; gap: 12px; min-height: 56px; padding: 8px 8px 8px 16px; color: inherit; text-decoration: none; }
    .row + .row { border-top: 1px solid var(--mat-sys-outline-variant); }
    .row:hover { background: color-mix(in srgb, var(--mat-sys-on-surface) 6%, transparent); }
    .row:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; }
    .gt { flex: 0 0 52px; text-align: center; padding: 6px 0; border-radius: 8px; background: var(--mat-sys-surface-container-high); font-family: ui-monospace, monospace; font-weight: 700; }
    .row-text { display: flex; min-width: 0; flex: 1 1 auto; flex-direction: column; }
    .chevron { flex: 0 0 auto; color: var(--mat-sys-on-surface-variant); }
    .note { margin: 0; font: var(--mat-sys-body-small); }
  `],
})
export class GenotypeTabComponent implements OnInit {
  private readonly api = inject(HealthApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  readonly genotype = signal<GenotypeDto | null>(null)
  readonly error = signal('')
  readonly busy = signal(false)
  readonly groups = computed(() => variantGroups(this.genotype()?.variants ?? []))
  readonly apoe = computed(() => apoeSummary(this.genotype()?.apoE ?? { label: null, rs429358: null, rs7412: null }))
  readonly hasApoe = computed(() => (this.genotype()?.variants ?? []).some(v => v.rsid === 'rs429358' || v.rsid === 'rs7412'))
  readonly notFound = computed(() => (this.genotype()?.variants ?? []).filter(v => v.status === 'not_found').length)
  readonly lastRead = computed(() => {
    const last = (this.genotype()?.variants ?? []).map(v => v.readAt).filter((d): d is string => !!d).sort().at(-1)
    return last ? dateLabel(last.slice(0, 10)) : ''
  })
  readonly reading = variantReading
  readonly gt = genotypeLabel
  readonly size = sizeLabel

  async ngOnInit(): Promise<void> { await this.load() }

  async reread(): Promise<void> {
    this.busy.set(true)
    try {
      const g = await firstValueFrom(this.api.rereadGenotype())
      this.genotype.set(g)
      this.snack.open(`${g.variants.length} variant${g.variants.length > 1 ? 's' : ''} relu${g.variants.length > 1 ? 's' : ''} dans le fichier`, undefined, { duration: 4000 })
    } catch (error) { this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 }) }
    finally { this.busy.set(false) }
  }

  async chooseFile(current: GenotypeSourceDto | null): Promise<void> {
    await this.after(openEditor<GenotypeFileDialogComponent, GenotypeSourceDto | null, string>(this.dialog, GenotypeFileDialogComponent, current).afterClosed())
  }

  async add(): Promise<void> {
    const g = this.genotype()
    if (!g) return
    const markers = (await firstValueFrom(this.api.markers()).catch(() => null))?.markers ?? []
    const data: VariantDialogData = { variant: null, groups: g.groups, markers, hasSource: !!g.source }
    await this.after(openEditor<VariantDialogComponent, VariantDialogData, string>(this.dialog, VariantDialogComponent, data).afterClosed())
  }

  private async after(closed: import('rxjs').Observable<string | undefined>): Promise<void> {
    const message = await firstValueFrom(closed)
    if (!message) return
    this.snack.open(message, undefined, { duration: 4000 })
    await this.load()
  }

  private async load(): Promise<void> {
    try { this.genotype.set(await firstValueFrom(this.api.genotype())); this.error.set('') }
    catch (error) { this.error.set(apiErrorMessage(error)) }
  }
}
