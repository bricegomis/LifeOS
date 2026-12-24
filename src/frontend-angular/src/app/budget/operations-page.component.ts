import { Component, computed, effect, ElementRef, inject, OnInit, signal, viewChild } from '@angular/core'
import { FormsModule } from '@angular/forms'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatFormFieldModule } from '@angular/material/form-field'
import { MatIconModule } from '@angular/material/icon'
import { MatInputModule } from '@angular/material/input'
import { MatMenuModule } from '@angular/material/menu'
import { MatSnackBar } from '@angular/material/snack-bar'
import { ActivatedRoute } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { DayService } from '@/app/core/navigation/day.service'
import { AddButtonComponent, type AddAction } from '@/app/shared/ui/add-button.component'
import { ConfirmService } from '@/app/shared/ui/confirm'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { pager } from '@/app/shared/ui/pager'
import { SearchFieldComponent } from '@/app/shared/ui/search-field.component'
import { ShowMoreComponent } from '@/app/shared/ui/show-more.component'
import { matchesQuery } from '@/app/shared/ui/list-page.component'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { BudgetApiService } from './budget-api.service'
import { BulkClassifyDialogComponent, type BulkClassifyDialogData, type BulkClassifyOutcome } from './bulk-classify-dialog.component'
import { classifiedLabel, cleanLabel, dayLabel, euro, matchesFilter, withValidation } from './budget-rules'
import type { BudgetImportDto, BudgetLineDto, BudgetOperationDto, BudgetOperationListDto, OperationFilter } from './budget.models'
import { ClassifyDialogComponent, type ClassifyDialogData } from './classify-dialog.component'
import { ALL_DATES, covers, isInverted, monthsPeriod, PERIOD_PRESETS, periodLabel, presetPeriod, type OperationPeriod, type PeriodPreset } from './operation-period'
import { OperationDialogComponent, type OperationDialogData } from './operation-dialog.component'
import { parisToday } from '@/app/core/paris-day'
import { plural } from '@/app/shared/plural'

/** Every operation, or those of a period (ADR 0020): OFX import, typed operations, classification, spreading, and the tick of what the user has checked. */
@Component({
  selector: 'app-budget-operations-page',
  standalone: true,
  imports: [AddButtonComponent, FormsModule, MatButtonModule, MatFormFieldModule, MatIconModule, MatInputModule, MatMenuModule, SearchFieldComponent, ShowMoreComponent, SkeletonComponent],
  template: `
    <div class="lo-page">
      <header class="lo-page-head">
        <div class="lo-page-title"><h1 class="lo-bar-title">Opérations</h1></div>
        <input #picker class="sr-only" type="file" accept=".ofx,.qfx,application/x-ofx" tabindex="-1" aria-hidden="true" (change)="importFile($event)" />
        <div class="lo-actions lo-desktop-only">
          <button mat-flat-button type="button" [disabled]="importing()" (click)="picker.click()"><mat-icon svgIcon="upload_file" />Importer un relevé OFX</button>
          <button mat-stroked-button type="button" (click)="addManual()"><mat-icon svgIcon="add" />Ajouter une opération</button>
        </div>
      </header>
      <app-add-button [actions]="addActions()" />
      @if (imported(); as i) {
        <div class="lo-notice import" role="status">
          <mat-icon svgIcon="check_circle" />
          <span>Relevé {{ i.from && i.to ? periodText({ from: i.from, to: i.to }) : '' }} : {{ plural(i.read, 'opération lue') }}, {{ plural(i.duplicates, 'déjà importée ignorée') }},
            {{ plural(i.created, 'nouvelle') }}. {{ plural(i.classified, 'rangée') }} par les règles, {{ i.unclassified }} à ranger.</span>
          <button mat-button type="button" (click)="imported.set(null)" aria-label="Fermer le message"><mat-icon svgIcon="close" /></button>
        </div>
      }
      <p class="lo-help">BoursoBank : Mes comptes › le compte › Opérations › Exporter, format OFX. Réimporter une période déjà importée est sans risque :
        les opérations déjà là sont reconnues et ignorées.</p>
      <div class="lo-filters">
        <app-search-field [(query)]="query" placeholder="Rechercher dans les libellés" label="Rechercher dans les libellés" />
        <button type="button" class="lo-filter-chip" [class.is-on]="preset() !== 'all'" [matMenuTriggerFor]="periodMenu" [attr.aria-label]="'Période : ' + presetLabel()">
          <mat-icon svgIcon="calendar_month" />{{ presetLabel() }}<mat-icon svgIcon="keyboard_arrow_down" /></button>
        <mat-menu #periodMenu="matMenu">
          @for (p of presets; track p.value) {
            <button mat-menu-item type="button" role="menuitemradio" [attr.aria-checked]="preset() === p.value" (click)="choosePeriod(p.value)">
              <mat-icon svgIcon="check" [class.is-hidden]="preset() !== p.value" />{{ p.label }}</button>
          }
        </mat-menu>
        @for (f of filters; track f.value) {
          <button type="button" class="lo-filter-chip" [class.is-on]="filter() === f.value" [attr.aria-pressed]="filter() === f.value" (click)="filter.set(f.value)">
            @if (filter() === f.value) { <mat-icon svgIcon="check" /> }{{ f.label }}{{ countOf(f.value) }}</button>
        }
      </div>
      @if (preset() === 'custom') {
        <div class="days" role="group" aria-label="Dates de la période">
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Du</mat-label>
            <input matInput type="date" name="from" max="9999-12-31" [ngModel]="custom().from" (ngModelChange)="setDay('from', $event)" />
          </mat-form-field>
          <mat-form-field appearance="outline" subscriptSizing="dynamic">
            <mat-label>Au</mat-label>
            <input matInput type="date" name="to" max="9999-12-31" [ngModel]="custom().to" (ngModelChange)="setDay('to', $event)" />
          </mat-form-field>
          <p class="lo-help">{{ inverted() ? 'La date de début est après la date de fin.' : 'Une date vide laisse la période ouverte de ce côté.' }}</p>
        </div>
      }
      @if (error()) { <p class="lo-error" role="alert">{{ error() }}</p> }
      @if (list(); as l) {
        @if (shown().length) {
          <div class="lo-section-head"><h2>{{ plural(shown().length, 'opération') }}@if (periodText(l); as text) { <span class="lo-muted when">{{ text }}</span> }</h2>
            <span class="sum"><span class="lo-muted">{{ euro(total(), true) }}</span>
              @if (narrowed() && shown().length > 1) {
                <button mat-stroked-button type="button" [disabled]="pending().size > 0" (click)="classifyAll()"><mat-icon svgIcon="playlist_add" />Tout ranger ({{ shown().length }})</button>
              }
              @if (toValidate().length > 1) {
                <button mat-stroked-button type="button" [disabled]="pending().size > 0" (click)="validateAll()"><mat-icon svgIcon="done_all" />Tout valider ({{ toValidate().length }})</button>
              }</span></div>
          <div class="lo-list">
            @for (o of page.items(); track o.id) {
              <div class="lo-row">
                @if (o.lineId) {
                  <button mat-icon-button type="button" class="check" [class.is-on]="o.validated" [disabled]="pending().has(o.id)" [attr.aria-pressed]="o.validated"
                    [attr.aria-label]="'Valider « ' + cleanLabel(o.label) + ' »'" [attr.title]="o.validated ? 'Validée : retirer la coche' : 'Valider le rangement'" (click)="validate(o)">
                    <mat-icon [svgIcon]="o.validated ? 'check_circle' : 'radio_button_unchecked'" /></button>
                } @else { <span class="check-space" aria-hidden="true"></span> }
                <button type="button" class="lo-row-main" (click)="classify(o)" [attr.aria-label]="cleanLabel(o.label) + ', ' + euro(o.amount, true) + ', ' + (o.lineName ?? 'non classée')">
                  <span class="lo-lead-icon" [class.is-pending]="!o.lineId"><mat-icon [svgIcon]="o.lineId ? icon(o) : 'help'" /></span>
                  <span class="lo-row-text">
                    <span class="lo-row-title">{{ cleanLabel(o.label) }}</span>
                    <span class="lo-row-sub">{{ dayLabel(o.date, today()) }} · {{ o.lineName ?? 'Non classée' }}{{ o.spread > 1 ? ' · étalée sur ' + o.spread + ' mois' : '' }}{{ o.source === 'manual' ? ' · saisie' : '' }}</span>
                  </span>
                  <span class="amount"><strong [class.is-positive]="o.amount > 0">{{ euro(o.amount, true) }}</strong><span class="lo-row-sub">{{ classifiedLabel(o) }}</span></span>
                </button>
              </div>
            }
          </div>
          <app-show-more [pager]="page" />
        } @else {
          <p class="lo-empty">{{ emptyText() }}</p>
        }
        @if (filter() === 'tovalidate') { <p class="lo-help">Coche une opération quand elle est dans la bonne ligne. Sinon, ouvre-la pour la ranger ailleurs.
          Ce que tu ranges toi-même est validé d’office.</p> }
        @if (filter() === 'spread') { <p class="lo-help">Une opération étalée compte pour une part dans chacun des mois qu’elle couvre, à partir de son mois :
          un achat fait avant la période y reste donc s’il compte encore.</p> }
        <p class="lo-help">La date est celle de l’achat lue dans le libellé (« CARTE 29/10/26 … »), sinon la date de débit.
          @for (a of l.accounts; track a.account) { Compte ····{{ a.account.slice(-4) }}{{ a.balance !== null ? ' : solde ' + euro(a.balance) + (a.balanceOn ? ' au ' + dayLabel(a.balanceOn, today()) : '') : '' }}. }</p>
      } @else if (!error()) { <app-skeleton /> }
    </div>
  `,
  styles: [`
    .import { display: flex; align-items: center; gap: 8px; }
    .import span { flex: 1 1 auto; }
    .days { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 12px; }
    .days mat-form-field { flex: 0 1 180px; width: auto; min-width: 0; }
    .days .lo-help { margin: 0; }
    .is-hidden { visibility: hidden; }
    .when { margin-left: 8px; font: var(--mat-sys-body-medium); }
    .sum { display: flex; flex-wrap: wrap; align-items: center; justify-content: flex-end; gap: 8px 12px; }
    .check { flex: 0 0 auto; margin-left: 4px; color: var(--mat-sys-on-surface-variant); }
    .check.is-on { color: var(--mat-sys-primary); }
    .check-space { flex: 0 0 44px; }
    .check + .lo-row-main, .check-space + .lo-row-main { padding-left: 4px; }
    .lo-row-text { overflow-wrap: anywhere; }
    /* The phone leaves the room to the label: the right column already says who classified; what is left to classify keeps its icon, in the tick's place. */
    @media (max-width: 760px) {
      .days mat-form-field { flex: 1 1 130px; }
      .lo-row-main { gap: 12px; padding-right: 12px; }
      .check + .lo-row-main { padding-left: 12px; }
      .check-space, .lo-lead-icon:not(.is-pending) { display: none; }
    }
    .amount { display: flex; flex: 0 0 auto; flex-direction: column; align-items: flex-end; text-align: right; }
    .is-positive { color: var(--mat-sys-primary); }
    .lo-lead-icon.is-pending { background: var(--mat-sys-error-container); color: var(--mat-sys-on-error-container); }
  `],
})
export class BudgetOperationsPageComponent implements OnInit {
  protected readonly plural = plural
  private readonly api = inject(BudgetApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly route = inject(ActivatedRoute)
  private readonly confirm = inject(ConfirmService)
  readonly today = inject(DayService).today
  readonly presets = PERIOD_PRESETS
  readonly preset = signal<PeriodPreset>('all')
  /** The days typed under « Du… au… ». */
  readonly custom = signal<OperationPeriod>(ALL_DATES)
  readonly period = computed(() => presetPeriod(this.preset(), this.custom(), this.today()), { equal: (a, b) => a.from === b.from && a.to === b.to })
  readonly inverted = computed(() => isInverted(this.period()))
  readonly filter = signal<OperationFilter>('all')
  readonly query = signal('')
  readonly list = signal<BudgetOperationListDto | null>(null)
  /** What the search finds in the list read, whatever the chip. */
  private readonly found = computed(() => (this.list()?.operations ?? []).filter(o => matchesQuery(o.label, this.query())))
  /** Search and chip together: under « À valider » a ticked row leaves at once, without waiting for the next read. */
  readonly shown = computed(() => this.found().filter(o => matchesFilter(o, this.filter())))
  readonly total = computed(() => this.shown().reduce((t, o) => t + o.amount, 0))
  /** A search or a chip gathered these rows: « Tout ranger » is offered, never on the whole list. */
  readonly narrowed = computed(() => !!this.query().trim() || this.filter() !== 'all')
  /** What « Tout valider » ticks: every row of the list, those not drawn yet included. */
  readonly toValidate = computed(() => this.shown().filter(o => o.lineId && !o.validated))
  readonly page = pager(() => this.shown(), () => [this.period(), this.filter(), this.query()])
  readonly imported = signal<BudgetImportDto | null>(null)
  readonly importing = signal(false)
  readonly error = signal('')
  readonly filters: { value: OperationFilter, label: string }[] = [{ value: 'all', label: 'Toutes' }, { value: 'unclassified', label: 'Non classées' },
    { value: 'tovalidate', label: 'À valider' }, { value: 'spread', label: 'Étalées' }]
  /** Operations whose tick is being saved. */
  readonly pending = signal<ReadonlySet<string>>(new Set())
  readonly euro = euro
  readonly dayLabel = dayLabel
  readonly cleanLabel = cleanLabel
  readonly classifiedLabel = classifiedLabel
  private lines: BudgetLineDto[] = []
  /** The last read asked for: an earlier one that answers late is dropped. */
  private reads = 0

  constructor() {
    const params = this.route.snapshot.queryParamMap
    const f = params.get('filter')
    if (f === 'unclassified' || f === 'tovalidate' || f === 'spread') this.filter.set(f)
    // The budget's month page opens the operations of its month.
    const month = params.get('month') ?? ''
    if (month === this.today().slice(0, 7)) this.preset.set('month')
    else if (/^\d{4}-(0[1-9]|1[0-2])$/.test(month)) { this.custom.set(monthsPeriod(month, month)); this.preset.set('custom') }
    effect(() => { if (!this.inverted()) void this.load(this.period(), this.filter()) })
  }

  async ngOnInit(): Promise<void> {
    try { this.lines = (await firstValueFrom(this.api.lines(true))).lines } catch { this.lines = [] }
  }

  private readonly picker = viewChild.required<ElementRef<HTMLInputElement>>('picker')
  /** The phone's + menu. */
  readonly addActions = computed<AddAction[]>(() => [
    { label: 'Importer un relevé OFX', icon: 'upload_file', disabled: this.importing(), run: () => this.picker().nativeElement.click() },
    { label: 'Ajouter une opération', icon: 'add', run: () => void this.addManual() },
  ])

  presetLabel(): string { return PERIOD_PRESETS.find(p => p.value === this.preset())!.label }
  periodText(period: OperationPeriod): string { return periodLabel(period, this.today()) }
  /** « Du… au… » starts from the period on screen. */
  choosePeriod(preset: PeriodPreset): void {
    if (preset === 'custom') this.custom.set(this.period())
    this.preset.set(preset)
  }
  setDay(bound: 'from' | 'to', day: string): void { this.custom.update(period => ({ ...period, [bound]: day || null })) }
  emptyText(): string {
    const query = this.query().trim()
    if (query && !this.found().length && this.list()?.operations.length) return `Aucun libellé ne contient « ${query} ».`
    if (query && this.filter() === 'tovalidate') return `Plus rien à valider avec « ${query} ».`
    const all = this.preset() === 'all'
    if (this.filter() === 'unclassified') return all ? 'Tout est rangé.' : 'Tout est rangé sur cette période.'
    if (this.filter() === 'tovalidate') return all ? 'Tout ce qui est rangé est validé.' : 'Tout ce qui est rangé est validé sur cette période.'
    if (this.filter() === 'spread') return all ? 'Aucune opération étalée.' : 'Aucune opération étalée sur cette période.'
    return all ? 'Aucune opération. Importe un relevé OFX de ta banque.' : 'Aucune opération sur cette période.'
  }
  countOf(filter: OperationFilter): string {
    const l = this.list()
    return !l ? '' : filter === 'unclassified' ? ` (${l.unclassifiedCount})` : filter === 'tovalidate' ? ` (${l.toValidateCount})` : ''
  }
  icon(o: BudgetOperationDto): string { return o.classifiedBy === 'rule' ? 'rule' : o.classifiedBy === 'assistant' ? 'smart_toy' : 'touch_app' }

  /** The tick shows at once; it comes back if the API refuses. */
  async validate(o: BudgetOperationDto): Promise<void> {
    if (this.pending().has(o.id)) return
    const leaves = this.filter() === 'tovalidate' && !o.validated
    if (await this.tick(new Set([o.id]), !o.validated, () => firstValueFrom(this.api.validateOperation(o.id, !o.validated))) && leaves)
      this.snack.open('Opération validée', 'Annuler', { duration: 5000 }).onAction().subscribe(() => void this.unvalidate(o.id))
  }

  /** « Annuler » brings back a row that left « À valider ». */
  private async unvalidate(id: string): Promise<void> {
    if (await this.tick(new Set([id]), false, () => firstValueFrom(this.api.validateOperation(id, false)))) await this.reload()
  }

  /** Ticks every classified operation of the list at once, search and filters included. */
  async validateAll(): Promise<void> {
    const ids = this.toValidate().map(o => o.id)
    const query = this.query().trim()
    if (!await this.confirm.ask({ message: `Valider les ${ids.length} opérations rangées de cette liste${query ? `, recherchées avec « ${query} »` : ''} ?`, confirmLabel: 'Tout valider' })) return
    if (await this.tick(new Set(ids), true, () => firstValueFrom(this.api.validateOperations(ids, true))))
      this.snack.open(`${ids.length} opérations validées`, undefined, { duration: 4000 })
  }

  private async tick(ids: ReadonlySet<string>, validated: boolean, save: () => Promise<unknown>): Promise<boolean> {
    this.pending.update(pending => new Set([...pending, ...ids]))
    this.list.update(l => l && withValidation(l, ids, validated))
    try { await save(); this.error.set(''); return true }
    catch (error) {
      this.list.update(l => l && withValidation(l, ids, !validated))
      this.error.set(apiErrorMessage(error))
      return false
    } finally {
      this.pending.update(pending => new Set([...pending].filter(id => !ids.has(id))))
    }
  }

  async importFile(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement
    const file = input.files?.[0]
    input.value = ''
    if (!file) return
    this.importing.set(true); this.error.set('')
    try {
      const result = await firstValueFrom(this.api.importStatement(file))
      this.imported.set(result)
      this.reveal(result.from, result.to)
      await this.reload()
    } catch (error) { this.error.set(apiErrorMessage(error)) }
    finally { this.importing.set(false) }
  }

  async classify(o: BudgetOperationDto): Promise<void> {
    if (!this.lines.length) { try { this.lines = (await firstValueFrom(this.api.lines(true))).lines } catch { /* shown in the dialog */ } }
    if (!this.lines.length) { this.snack.open('Crée d’abord tes lignes prévues.', undefined, { duration: 4000 }); return }
    const result = await firstValueFrom(openEditor<ClassifyDialogComponent, ClassifyDialogData, unknown>(this.dialog, ClassifyDialogComponent, { operation: o, lines: this.lines }).afterClosed())
    if (!result) return
    if (result === 'deleted') this.snack.open('Opération supprimée', undefined, { duration: 4000 })
    else {
      const r = result as { operation: BudgetOperationDto, rule: unknown, classified: number }
      this.snack.open(r.operation.lineName ? `Rangée dans « ${r.operation.lineName} »${r.rule ? ' · règle créée' + (r.classified ? `, ${r.classified} autre${r.classified > 1 ? 's' : ''} rangée${r.classified > 1 ? 's' : ''}` : '') : ''}` : 'Remise en non classée',
        undefined, { duration: 5000 })
    }
    await this.reload()
  }

  /** Every row of the list, those not drawn yet included, goes to one line. */
  async classifyAll(): Promise<void> {
    const operations = this.shown()
    if (!this.lines.length) { try { this.lines = (await firstValueFrom(this.api.lines(true))).lines } catch { /* shown below */ } }
    if (!this.lines.length) { this.snack.open('Crée d’abord tes lignes prévues.', undefined, { duration: 4000 }); return }
    const r = await firstValueFrom(openEditor<BulkClassifyDialogComponent, BulkClassifyDialogData, BulkClassifyOutcome>(this.dialog, BulkClassifyDialogComponent,
      { operations, lines: this.lines, query: this.query() }).afterClosed())
    if (!r) return
    this.snack.open(`${plural(r.changed, 'opération rangée')} dans « ${r.lineName} »${r.rule ? ' · règle créée' + (r.classified ? `, ${plural(r.classified, 'autre rangée')}` : '') : ''}`,
      undefined, { duration: 5000 })
    await this.reload()
  }

  async addManual(): Promise<void> {
    if (!this.lines.length) { try { this.lines = (await firstValueFrom(this.api.lines(true))).lines } catch { /* empty list */ } }
    const today = parisToday()
    const result = await firstValueFrom(openEditor<OperationDialogComponent, OperationDialogData, BudgetOperationDto>(this.dialog, OperationDialogComponent, { lines: this.lines, today }).afterClosed())
    if (!result) return
    this.snack.open('Opération ajoutée', undefined, { duration: 4000 })
    this.reveal(result.date)
    await this.reload()
  }

  /** Leaves a period that would hide what was just added. */
  private reveal(...days: (string | null)[]): void {
    if (days.some(day => day && !covers(this.period(), day))) this.preset.set('all')
  }

  private reload(): Promise<void> { return this.load(this.period(), this.filter()) }

  private async load(period: OperationPeriod, filter: OperationFilter): Promise<void> {
    const read = ++this.reads
    try {
      const list = await firstValueFrom(this.api.operations(period, filter))
      if (read === this.reads) { this.list.set(list); this.error.set('') }
    } catch (error) { if (read === this.reads) this.error.set(apiErrorMessage(error)) }
  }
}
