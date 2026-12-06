import { BreakpointObserver } from '@angular/cdk/layout'
import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { toSignal } from '@angular/core/rxjs-interop'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatSnackBar } from '@angular/material/snack-bar'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { firstValueFrom, map, type Observable } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { HANDSET_QUERY } from '@/app/shared/ui/breakpoints'
import { ConfirmService } from '@/app/shared/ui/confirm'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { formatDate } from '../shared/format'
import { KitchenEquipmentDialogComponent } from './kitchen-equipment-dialog.component'
import { NeedRuleDialogComponent, type NeedRuleDialogData } from './need-rule-dialog.component'
import { NeedStepDialogComponent } from './need-step-dialog.component'
import { NeedTrialDialogComponent, type NeedTrialDialogData } from './need-trial-dialog.component'
import { NeedsApiService } from './needs-api.service'
import type { FoodNeedsDto, KitchenEquipmentDto, NeedEntryDto, NeedRuleDto, ProfileNeedsDto } from './needs.models'
import { NeedsTextDialogComponent, type NeedsTextDialogData } from './needs-text-dialog.component'
import { equipmentGroups, lastTrial, splitRules, stepCounts, stepSummary, trialText, verdictOf } from './needs-rules'

const KITCHEN = 'kitchen'

/**
 * Food needs (ADR 0030): one tab per household profile (needs to avoid, limit or reintroduce, each reintroduction with its
 * current step and trial journal tied to library foods, notes) and « Cuisine du foyer » (equipment had or not, habits).
 * Claude reads this page before suggesting, creating or planning a recipe.
 */
@Component({
  selector: 'app-needs-page',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink, SkeletonComponent],
  templateUrl: './needs-page.component.html',
  styleUrl: './needs-page.component.css',
})
export class NeedsPageComponent implements OnInit {
  private readonly api = inject(NeedsApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly confirm = inject(ConfirmService)
  private readonly router = inject(Router)
  private readonly route = inject(ActivatedRoute)
  readonly handset = toSignal(inject(BreakpointObserver).observe(HANDSET_QUERY).pipe(map(state => state.matches)),
    { initialValue: globalThis.matchMedia?.(HANDSET_QUERY).matches ?? false })
  readonly data = signal<FoodNeedsDto | null>(null)
  readonly error = signal('')
  readonly tab = signal(this.route.snapshot.queryParamMap.get('tab') ?? '')
  readonly open = signal<ReadonlySet<string>>(new Set())
  readonly kitchen = KITCHEN

  readonly profile = computed<ProfileNeedsDto | null>(() => {
    const profiles = this.data()?.profiles ?? []
    if (this.tab() === KITCHEN) return null
    return profiles.find(p => p.profileId === this.tab()) ?? profiles[0] ?? null
  })
  readonly isKitchen = computed(() => this.tab() === KITCHEN)
  readonly split = computed(() => splitRules(this.profile()?.rules ?? []))
  readonly equipment = computed(() => equipmentGroups(this.data()?.equipment ?? []))

  readonly date = formatDate
  readonly summary = stepSummary
  readonly counts = stepCounts
  readonly last = lastTrial
  readonly trialText = trialText
  readonly verdict = verdictOf

  async ngOnInit(): Promise<void> { await this.load() }

  select(tab: string): void {
    this.tab.set(tab)
    void this.router.navigate([], { relativeTo: this.route, queryParams: { tab }, replaceUrl: true })
  }

  initial(name: string): string { return (name.trim()[0] ?? '?').toLocaleUpperCase('fr') }
  isOpen(rule: NeedRuleDto): boolean { return this.open().has(rule.id) }
  toggle(rule: NeedRuleDto): void {
    const next = new Set(this.open())
    if (!next.delete(rule.id)) next.add(rule.id)
    this.open.set(next)
  }

  addRule(): void {
    const p = this.profile()
    if (p) void this.editRule(null, p)
  }

  editRule(rule: NeedRuleDto | null, profile = this.profile()): Promise<void> {
    if (!profile) return Promise.resolve()
    const data: NeedRuleDialogData = { profileId: profile.profileId, profileName: profile.profileName, rule }
    return this.after(openEditor<NeedRuleDialogComponent, NeedRuleDialogData, string>(this.dialog, NeedRuleDialogComponent, data).afterClosed())
  }

  changeStep(rule: NeedRuleDto): Promise<void> {
    return this.after(openEditor<NeedStepDialogComponent, NeedRuleDto, string>(this.dialog, NeedStepDialogComponent, rule).afterClosed())
  }

  trial(rule: NeedRuleDto, entry: NeedEntryDto | null): Promise<void> {
    return this.after(openEditor<NeedTrialDialogComponent, NeedTrialDialogData, string>(this.dialog, NeedTrialDialogComponent, { rule, entry }).afterClosed())
  }

  async removeStep(rule: NeedRuleDto, entry: NeedEntryDto): Promise<void> {
    if (!await this.confirm.ask({ message: 'Retirer ce changement de palier du journal ? Le palier actuel ne change pas.', confirmLabel: 'Retirer', danger: true })) return
    try {
      await firstValueFrom(this.api.removeEntry(rule.id, entry.id))
      this.snack.open('Changement retiré du journal', undefined, { duration: 4000 })
      await this.load()
    } catch (error) { this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 }) }
  }

  editNotes(): Promise<void> {
    const p = this.profile()
    if (!p) return Promise.resolve()
    return this.text({ heading: `Notes — ${p.profileName}`, label: 'Notes', text: p.notes,
      hint: 'Goûts, aliments pas aimés, contexte : Claude les lit avec les règles.', save: text => this.api.setNotes(p.profileId, text) })
  }

  editHabits(): Promise<void> {
    return this.text({ heading: 'Habitudes de cuisine', label: 'Habitudes', text: this.data()?.habits ?? null,
      hint: 'Ex. je cuisine en lot le dimanche, 30 minutes au plus en semaine.', save: text => this.api.setHabits(text) })
  }

  editEquipment(equipment: KitchenEquipmentDto | null): Promise<void> {
    return this.after(openEditor<KitchenEquipmentDialogComponent, KitchenEquipmentDto | null, string>(this.dialog, KitchenEquipmentDialogComponent, equipment).afterClosed())
  }

  add(): void {
    if (this.isKitchen()) void this.editEquipment(null)
    else this.addRule()
  }

  private text(data: NeedsTextDialogData): Promise<void> {
    return this.after(openEditor<NeedsTextDialogComponent, NeedsTextDialogData, string>(this.dialog, NeedsTextDialogComponent, data).afterClosed())
  }

  private async after(closed: Observable<string | undefined>): Promise<void> {
    const message = await firstValueFrom(closed)
    if (!message) return
    this.snack.open(message, undefined, { duration: 4000 })
    await this.load()
  }

  private async load(): Promise<void> {
    try {
      this.data.set(await firstValueFrom(this.api.needs()))
      this.error.set('')
    } catch (error) { this.error.set(apiErrorMessage(error)) }
  }
}
