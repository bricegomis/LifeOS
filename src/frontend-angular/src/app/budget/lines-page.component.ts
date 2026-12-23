import { NgTemplateOutlet } from '@angular/common'
import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { ListPageComponent, matchesQuery } from '@/app/shared/ui/list-page.component'
import { BudgetApiService } from './budget-api.service'
import { amountLabel, euro, kindOf, monthLabel, stopLabel } from './budget-rules'
import type { BudgetLineDto, BudgetLineListDto } from './budget.models'
import { IncomeShareComponent } from './income-share.component'
import { incomeShare, plannedSummary, posteSlots, shareBar, shareParts, shareScale, slotBackground } from './income-share'
import { LineDialogComponent, type LineDialogData, type LineDialogResult } from './line-dialog.component'
import { ShareMeterComponent } from './share-meter.component'
import { parisToday } from '@/app/core/paris-day'

/**
 * The planned lines (ADR 0020): the planned month on the planned income (one bar, each poste's share), then the postes,
 * each folded with its gauge and share of the income, then incomes and off-budget lines; stopped ones on demand.
 */
@Component({
  selector: 'app-budget-lines-page',
  standalone: true,
  imports: [IncomeShareComponent, ListPageComponent, MatIconModule, NgTemplateOutlet, RouterLink, ShareMeterComponent],
  template: `
    <app-list-page heading="Lignes prévues" addLabel="Ajouter une ligne" archivedLabel="Afficher les arrêtées" [(query)]="query" [(showArchived)]="showStopped" (add)="add()"
      intro="Le prévu de chaque mois. Un changement de montant vaut à partir du mois choisi ; les mois passés gardent leur prévu.">
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if (list(); as l) {
        @if (share(); as s) {
          <section class="lo-section lo-card share-card" aria-labelledby="share-title">
            <div class="lo-section-head"><h2 id="share-title">Ton prévu sur ton revenu</h2><span class="lo-muted">{{ monthLabel(l.month) }}</span></div>
            <div class="lo-stats">
              <div class="lo-stat"><span class="lo-stat-label">Revenu prévu</span><span class="lo-stat-value">{{ amount(s.summary.income) }}</span><span class="lo-stat-note">= 100 %</span></div>
              <div class="lo-stat"><span class="lo-stat-label">Dépenses prévues</span><span class="lo-stat-value">{{ amount(s.summary.expenses) }}</span><span class="lo-stat-note">{{ ofIncome(s.summary.expenses) }} du revenu</span></div>
              @if (s.gap >= 0.5) {
                <div class="lo-stat"><span class="lo-stat-label">Manque chaque mois</span><span class="lo-stat-value is-negative">−{{ amount(s.gap) }}</span><span class="lo-stat-note">le prévu dépasse le revenu</span></div>
              } @else {
                <div class="lo-stat"><span class="lo-stat-label">Reste chaque mois</span><span class="lo-stat-value">{{ amount(-s.gap) }}</span><span class="lo-stat-note">à épargner ou à placer</span></div>
              }
            </div>
            <app-income-share [bars]="s.bars" [income]="s.summary.income" />
            <p class="lo-help">Fixes {{ amount(s.summary.fixed) }} ({{ ofIncome(s.summary.fixed) }} du revenu) · enveloppes {{ amount(s.summary.envelopes) }} ({{ ofIncome(s.summary.envelopes) }}) ·
              après les fixes, il reste {{ amount(s.summary.income - s.summary.fixed) }} pour les enveloppes.</p>
          </section>
        } @else if (summary().expenses > 0) {
          <p class="lo-help">Aucun revenu prévu : ajoute ta ligne de salaire (type Revenu) pour voir chaque poste sur ton revenu.</p>
        }
        @if (postes().length) {
          <section class="lo-section" aria-labelledby="postes-title">
            <div class="lo-section-head"><h2 id="postes-title">Postes</h2><span class="lo-muted">Part du revenu prévu</span></div>
            <div class="lo-list">
              @for (g of postes(); track g.name) {
                <div class="poste">
                  <button type="button" class="lo-row-main poste-head" [attr.aria-expanded]="isOpen(g.name)" (click)="toggle(g.name)">
                    <span class="swatch" [style.background]="background(g.name)" aria-hidden="true"></span>
                    <span class="lo-row-text"><span class="lo-row-title">{{ g.name }}</span><span class="lo-row-sub">{{ g.lines.length }} ligne{{ g.lines.length > 1 ? 's' : '' }}</span></span>
                    <app-share-meter class="meter" [value]="g.planned" [income]="summary().income" [slot]="slots().get(g.name)" />
                    <span class="amount"><strong>{{ amount(g.planned) }}</strong><span class="lo-row-sub">{{ ofIncome(g.planned) }}</span></span>
                    <mat-icon class="chevron" svgIcon="keyboard_arrow_down" aria-hidden="true" />
                  </button>
                  @if (isOpen(g.name)) {
                    <div class="poste-lines">@for (line of g.lines; track line.id) { <ng-container *ngTemplateOutlet="row; context: { $implicit: line }" /> }</div>
                  }
                </div>
              }
            </div>
          </section>
        }
        @for (g of others(); track g.name) {
          <section class="lo-section">
            <div class="lo-section-head"><h2>{{ g.name }}</h2>@if (g.planned) { <span class="lo-muted">{{ euro(g.planned) }} par mois</span> }</div>
            <div class="lo-list">@for (line of g.lines; track line.id) { <ng-container *ngTemplateOutlet="row; context: { $implicit: line }" /> }</div>
          </section>
        }
        @if (!postes().length && !others().length) {
          <p class="lo-empty">{{ l.lines.length ? 'Aucun résultat.' : 'Aucune ligne. Ajoute « Courses » en enveloppe, ou demande à Claude de reprendre ton fichier Excel.' }}</p>
        }
      }
    </app-list-page>
    <ng-template #row let-line>
      <div class="lo-row">
        <a class="lo-row-main" [routerLink]="['/budget/line', line.id]">
          <span class="lo-lead-icon"><mat-icon [svgIcon]="kindOf(line.kind).icon" /></span>
          <span class="lo-row-text">
            <span class="lo-row-title">{{ line.name }}</span>
            <span class="lo-row-sub">{{ amountLabel(line) }}{{ line.reduce ? ' · à diminuer' : '' }}{{ stopSuffix(line) }}</span>
          </span>
          @if (line.kind !== 'extra' && line.kind !== 'off') { <strong class="amount">{{ euro(line.planned) }}</strong> }
        </a>
      </div>
    </ng-template>
  `,
  styles: [`
    a.lo-row-main { text-decoration: none; }
    .amount { display: flex; flex: 0 0 auto; flex-direction: column; align-items: flex-end; text-align: right; }
    .share-card { padding: 16px; }
    .lo-stat { display: flex; flex-direction: column; }
    .is-negative { color: var(--mat-sys-error); }
    .poste + .poste { border-top: 1px solid var(--mat-sys-outline-variant); }
    .poste-head { width: 100%; min-height: 64px; cursor: pointer; font: inherit; }
    .poste-head .lo-row-text { flex: 0 1 220px; }
    .swatch { width: 14px; height: 14px; flex: 0 0 14px; border-radius: 4px; }
    .meter { flex: 1 1 auto; min-width: 60px; }
    .chevron { flex: 0 0 24px; color: var(--mat-sys-on-surface-variant); transition: transform 150ms; }
    .poste-head[aria-expanded="true"] .chevron { transform: rotate(180deg); }
    .poste-lines { padding-left: 24px; border-top: 1px solid var(--mat-sys-outline-variant); background: var(--mat-sys-surface-container-low); }
    @media (max-width: 760px) {
      .poste-head { flex-wrap: wrap; row-gap: 8px; }
      .poste-head .lo-row-text { flex: 1 1 0; }
      .meter { flex: 1 0 100%; order: 5; }
    }
    @media (prefers-reduced-motion: reduce) { .chevron { transition: none; } }
  `],
})
export class BudgetLinesPageComponent implements OnInit {
  private readonly api = inject(BudgetApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  readonly query = signal('')
  readonly showStopped = signal(false)
  readonly list = signal<BudgetLineListDto | null>(null)
  readonly error = signal('')
  readonly opened = signal<ReadonlySet<string>>(new Set())
  readonly euro = euro
  readonly kindOf = kindOf
  readonly amountLabel = amountLabel
  readonly monthLabel = monthLabel
  /** The planned month of every active line, whatever the search. */
  readonly summary = computed(() => plannedSummary(this.list()?.lines ?? []))
  readonly slots = computed(() => posteSlots(this.summary().postes))
  readonly share = computed(() => {
    const s = this.summary()
    if (s.income <= 0 || s.expenses <= 0) return null
    const bar = shareBar('Prévu', shareParts(s.postes, this.slots()), s.income, shareScale(s.income, s.expenses))
    return { summary: s, bars: [bar], gap: s.expenses - s.income }
  })
  readonly groups = computed(() => {
    const lines = (this.list()?.lines ?? []).filter((l: BudgetLineDto) => (this.showStopped() || l.active)
      && (matchesQuery(l.name, this.query()) || matchesQuery(l.category, this.query())))
    const names = [...new Set(lines.map(l => l.category))]
    return names.map(name => {
      const ls = lines.filter(l => l.category === name)
      const isPoste = ls.some(l => l.kind === 'fixed' || l.kind === 'envelope' || l.kind === 'extra')
      return { name, lines: ls, isPoste, planned: ls.filter(l => l.kind !== 'income').reduce((t, l) => t + (l.active ? l.planned : 0), 0) }
    })
  })
  /** Postes, biggest planned first; incomes and off-budget lines stay plain sections after them. */
  readonly postes = computed(() => this.groups().filter(g => g.isPoste).sort((a, b) => b.planned - a.planned || a.name.localeCompare(b.name, 'fr')))
  readonly others = computed(() => this.groups().filter(g => !g.isPoste))

  async ngOnInit(): Promise<void> { await this.load() }

  amount(value: number): string { return euro(Math.round(value)) }
  /** The row's stop, after its amount: « · s’arrête en décembre 2099 ». */
  stopSuffix(line: BudgetLineDto): string {
    const stop = stopLabel(line)
    return stop ? ` · ${stop.toLowerCase()}` : ''
  }
  ofIncome(value: number): string { return incomeShare(value, this.summary().income) }
  background(name: string): string { return slotBackground(this.slots().get(name)) }
  /** A search opens every poste it matches. */
  isOpen(name: string): boolean { return !!this.query().trim() || this.opened().has(name) }
  toggle(name: string): void {
    const next = new Set(this.opened())
    if (next.has(name)) next.delete(name)
    else next.add(name)
    this.opened.set(next)
  }

  async add(): Promise<void> {
    const l = this.list()
    const data: LineDialogData = { line: null, categories: l?.categories ?? [], currentMonth: l?.month ?? parisToday().slice(0, 7),
      supplementsMonthlyCost: l?.supplementsMonthlyCost ?? 0 }
    const result = await firstValueFrom(openEditor<LineDialogComponent, LineDialogData, LineDialogResult>(this.dialog, LineDialogComponent, data).afterClosed())
    if (!result) return
    this.snack.open(result.message, undefined, { duration: 4000 })
    await this.load()
  }

  private async load(): Promise<void> {
    try { this.list.set(await firstValueFrom(this.api.lines(true))); this.error.set('') }
    catch (error) { this.error.set(apiErrorMessage(error)) }
  }
}
