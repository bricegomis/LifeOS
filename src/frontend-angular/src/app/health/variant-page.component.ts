import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { genotypeLabel, variantReading } from './genotype-rules'
import { HealthApiService } from './health-api.service'
import type { GeneticVariantDto, GenotypeDto, MarkerDto } from './health.models'
import { dateLabel, readValueLabel, STATUS } from './marker-rules'
import { VariantDialogComponent, type VariantDialogData } from './variant-dialog.component'

/** One followed genetic variant (ADR 0026): genotype, watched allele, what it means, linked markers and the file it was read in. */
@Component({
  selector: 'app-variant-page',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink, SkeletonComponent],
  template: `
    <div class="lo-page detail-page">
      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (variant(); as v) {
        <header class="head">
          <a mat-icon-button class="lo-back-link" routerLink="/health/analyses" [queryParams]="{ tab: 'genotype' }" aria-label="Retour au génotype"><mat-icon svgIcon="arrow_back" /></a>
          <h1 class="lo-bar-title head-title">{{ v.name }}</h1>
          <button mat-icon-button type="button" (click)="edit(v)" aria-label="Modifier le variant" title="Modifier le variant"><mat-icon svgIcon="edit" /></button>
        </header>
        <div class="summary">
          <span class="gt">{{ gt(v) }}</span>
          <span class="summary-text"><span class="lo-muted">{{ v.gene ? v.gene + ' · ' : '' }}{{ v.rsid }}{{ v.group ? ' · ' + v.group : '' }}</span>
            <span [class]="'lo-tag ' + reading(v).tag">{{ reading(v).label }}</span></span>
        </div>
        <p class="lo-notice">{{ v.watchAllele ? 'Allèle à surveiller : ' + v.watchAllele + ', sur le brin « + » du génome (GRCh38).' : 'Pas d’allèle à surveiller : le génotype est seulement affiché.' }}</p>
        <section class="lo-card about" aria-label="À savoir">
          <div class="detail"><span class="lo-field-label">À quoi il sert</span><p class="text">{{ v.about || '—' }}</p></div>
          <div class="detail is-now"><span class="lo-field-label">Ce que dit ton génotype</span><p class="text">{{ v.means || '—' }}</p></div>
          <div class="detail"><span class="lo-field-label">Ce qu’on peut faire</span><p class="text">{{ v.todo || '—' }}</p></div>
          <p class="lo-muted note">Informatif, ne remplace pas l’avis d’un médecin.</p>
        </section>
        <section class="lo-section" aria-labelledby="linked">
          <h2 id="linked">Marqueurs liés</h2>
          @if (linked().length) {
            <div class="lo-card">
              @for (m of linked(); track m.id) {
                <a class="row" [routerLink]="['/health/marker', m.id]">
                  <mat-icon svgIcon="biotech" class="row-icon" />
                  <span class="row-text"><strong>{{ m.name }}</strong><span class="lo-muted">{{ lastLine(m) }}</span></span>
                  @if (m.status) { <span [class]="'lo-tag ' + status[m.status].tag">{{ status[m.status].label }}</span> } @else { <span class="lo-tag is-off">À faire</span> }
                </a>
              }
            </div>
          } @else { <p class="lo-muted">Aucun marqueur lié. Ajoute-en depuis « Modifier ».</p> }
        </section>
        <p class="lo-muted note">{{ sourceLine(v) }}</p>
      } @else if (!error()) { <app-skeleton variant="page" /> }
    </div>
  `,
  styles: [`
    .head { display: flex; align-items: center; gap: 4px; }
    .head-title { flex: 1 1 auto; min-width: 0; margin: 0; }
    .summary { display: flex; flex-wrap: wrap; align-items: center; gap: 16px; }
    .gt { min-width: 72px; padding: 12px; box-sizing: border-box; border-radius: 12px; text-align: center; background: var(--mat-sys-surface-container-high);
      font-family: ui-monospace, monospace; font-size: 24px; font-weight: 700; }
    .summary-text { display: flex; flex-direction: column; align-items: flex-start; gap: 4px; }
    .about { display: flex; flex-direction: column; }
    .detail { display: flex; flex-direction: column; padding: 12px 16px; }
    .detail + .detail { border-top: 1px solid var(--mat-sys-outline-variant); }
    .is-now { border-left: 4px solid var(--mat-sys-primary); }
    .text { margin: 4px 0 0; white-space: pre-line; }
    .note { margin: 0; padding: 8px 16px 12px; font: var(--mat-sys-body-small); }
    .row { display: flex; align-items: center; gap: 12px; min-height: 56px; padding: 8px 16px; color: inherit; text-decoration: none; }
    .row + .row { border-top: 1px solid var(--mat-sys-outline-variant); }
    .row:hover { background: color-mix(in srgb, var(--mat-sys-on-surface) 6%, transparent); }
    .row-icon { color: var(--mat-sys-primary); flex: 0 0 auto; }
    .row-text { display: flex; min-width: 0; flex: 1 1 auto; flex-direction: column; }
  `],
})
export class VariantPageComponent implements OnInit {
  private readonly api = inject(HealthApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id') ?? ''
  readonly genotype = signal<GenotypeDto | null>(null)
  readonly markers = signal<MarkerDto[]>([])
  readonly error = signal('')
  readonly variant = computed(() => this.genotype()?.variants.find(v => v.id === this.id) ?? null)
  readonly linked = computed(() => this.markers().filter(m => this.variant()?.markerIds.includes(m.id)))
  readonly reading = variantReading
  readonly gt = genotypeLabel
  readonly status = STATUS

  async ngOnInit(): Promise<void> { await this.load() }

  lastLine(m: MarkerDto): string {
    const last = m.values.at(-1)
    return last ? `Dernière : ${readValueLabel(last, m.unit)}, le ${dateLabel(last.day)}` : 'Jamais mesuré'
  }

  sourceLine(v: GeneticVariantDto): string {
    const s = this.genotype()?.source
    const file = s ? `${s.fileName ?? 'fichier.txt'} (document « ${s.documentTitle} »)` : 'ton fichier de génotype'
    const day = v.readAt ? dateLabel(v.readAt.slice(0, 10)) : ''
    if (v.status === 'unread') return 'Pas encore lu : choisis ton fichier de génotype dans l’onglet Génotype.'
    if (v.status === 'not_found') return `Cherché dans ${file} le ${day} : absent du fichier.`
    return `Lu dans ${file} le ${day}.`
  }

  async edit(v: GeneticVariantDto): Promise<void> {
    const g = this.genotype()
    const data: VariantDialogData = { variant: v, groups: g?.groups ?? [], markers: this.markers(), hasSource: !!g?.source }
    const message = await firstValueFrom(openEditor<VariantDialogComponent, VariantDialogData, string>(this.dialog, VariantDialogComponent, data).afterClosed())
    if (!message) return
    this.snack.open(message, undefined, { duration: 4000 })
    if (message.startsWith('Variant retiré')) { await this.router.navigate(['/health/analyses'], { queryParams: { tab: 'genotype' } }); return }
    await this.load()
  }

  private async load(): Promise<void> {
    try {
      const [genotype, markers] = await Promise.all([firstValueFrom(this.api.genotype()), firstValueFrom(this.api.markers(true))])
      this.genotype.set(genotype); this.markers.set(markers.markers)
      this.error.set(genotype.variants.some(v => v.id === this.id) ? '' : 'Variant introuvable.')
    } catch (error) { this.error.set(apiErrorMessage(error)) }
  }
}
