import { Component, computed, inject, OnInit, signal } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatDialog } from '@angular/material/dialog'
import { MatIconModule } from '@angular/material/icon'
import { MatMenuModule } from '@angular/material/menu'
import { MatSnackBar } from '@angular/material/snack-bar'
import { ActivatedRoute, Router, RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { apiErrorMessage } from '@/app/core/api/lifeos-api.service'
import { openEditor } from '@/app/shared/ui/editor-dialog'
import { SkeletonComponent } from '@/app/shared/ui/skeleton.component'
import { BagCardsDialogComponent, type BagCardsDialogData } from './bag-cards-dialog.component'
import { BagDialogComponent, type BagDialogData } from './bag-dialog.component'
import { bagColor, bagIcon, cardLabel, packing } from './bag-rules'
import { TasksApiService } from './tasks-api.service'
import type { BagDto, BagItemDto } from './tasks.models'

/**
 * One « Prêt à partir » bag (ADR 0051), to pack: each item is ticked with one touch, « Réinitialiser » unticks everything for the
 * next time. The pencil edits the list; the menu duplicates or archives the bag.
 */
@Component({
  selector: 'app-bag-page',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, MatMenuModule, RouterLink, SkeletonComponent],
  template: `
    <div class="lo-page">
      @if (error()) { <p class="lo-empty" role="alert">{{ error() }}</p> }
      @if (bag(); as b) {
        <header class="head">
          <a mat-icon-button class="lo-back-link" routerLink="/tasks/bags" aria-label="Retour aux sacs"><mat-icon svgIcon="arrow_back" /></a>
          <h1 class="lo-bar-title head-title">Prêt à partir</h1>
          @if (b.archived) {
            <button mat-flat-button type="button" [disabled]="busy()" (click)="restore()"><mat-icon svgIcon="unarchive" />Restaurer</button>
          } @else {
            <button mat-flat-button type="button" class="lo-desktop-only" (click)="edit(b)"><mat-icon svgIcon="edit" />Modifier</button>
            <button mat-icon-button type="button" class="lo-phone-only" (click)="edit(b)" aria-label="Modifier le sac" title="Modifier le sac"><mat-icon svgIcon="edit" /></button>
            <button mat-icon-button type="button" [matMenuTriggerFor]="menu" aria-label="Plus d’actions" title="Plus d’actions"><mat-icon svgIcon="more_vert" /></button>
            <mat-menu #menu="matMenu" xPosition="before">
              <button mat-menu-item type="button" [disabled]="busy()" (click)="duplicate()"><mat-icon svgIcon="content_copy" />Dupliquer</button>
              <button mat-menu-item type="button" [disabled]="busy()" (click)="archive()"><mat-icon svgIcon="archive" />Archiver</button>
            </mat-menu>
          }
        </header>

        <div class="band" [style.background]="color(b.color)">
          <mat-icon [svgIcon]="icon(b.icon)" />
          <div class="band-text">
            <h2>{{ b.name }}</h2>
            <span role="status">{{ b.archived ? 'Archivé' : progress().done + ' sur ' + progress().total + ' dans le sac' }}</span>
          </div>
        </div>
        @if (!b.archived) {
          <div class="bar" role="progressbar" [attr.aria-valuenow]="progress().percent" aria-valuemin="0" aria-valuemax="100" aria-label="Préparation du sac">
            <span [style.width.%]="progress().percent" [style.background]="color(b.color)"></span></div>
        }

        @if (b.items.length) {
          <div class="lists" [style.--bag]="color(b.color)">
            @for (section of sections(); track section.optional) {
              <div class="lo-list" [class.is-optional]="section.optional" role="group" [attr.aria-label]="section.optional ? 'En option' : 'À emporter'">
                @if (section.optional) { <p class="optional-title">En option</p> }
                @for (item of section.items; track item.id) {
                  <button type="button" class="lo-row item" role="checkbox" [attr.aria-checked]="item.packed" [class.is-packed]="item.packed"
                    [disabled]="b.archived" (click)="tick(item)">
                    <span class="box">@if (item.packed) { <mat-icon svgIcon="check" /> }</span><span class="label">{{ item.label }}</span>
                  </button>
                }
              </div>
            }
          </div>
        } @else { <p class="lo-empty">Ce sac est vide. Ajoute ce qu’il faut emporter avec « Modifier ».</p> }

        @if (!b.archived) {
          <div class="actions">
            <button mat-stroked-button type="button" [disabled]="busy() || !ticked()" (click)="reset()"><mat-icon svgIcon="restart_alt" />Réinitialiser</button>
            <button mat-stroked-button type="button" (click)="print(b)"><mat-icon svgIcon="print" />Générer la fiche</button>
            <span class="lo-tag" [class.is-ok]="b.cardState === 'current'" [class.is-warn]="b.cardState === 'stale'">{{ card(b) }}</span>
          </div>
        }
      } @else if (!error()) { <app-skeleton variant="page" /> }
    </div>
  `,
  styles: [`
    .head { display: flex; align-items: center; gap: 4px; }
    .head-title { flex: 1 1 auto; margin: 0; font: var(--mat-sys-title-large); }
    .band { display: flex; align-items: center; gap: 16px; padding: 16px 20px; border-radius: 16px; color: var(--lo-on-bag); }
    .band mat-icon { width: 44px; height: 44px; flex: none; }
    .band-text { display: flex; min-width: 0; flex-direction: column; gap: 2px; }
    .band h2 { margin: 0; font: var(--mat-sys-title-large); overflow-wrap: anywhere; }
    .bar { height: 8px; flex: none; overflow: hidden; border-radius: 4px; background: var(--mat-sys-surface-container-highest); }
    .bar span { display: block; height: 100%; transition: width .2s; }
    .lists { display: grid; align-items: start; grid-template-columns: repeat(auto-fit, minmax(min(300px, 100%), 1fr)); gap: 16px; }
    .is-optional { border: 2px solid var(--bag); }
    .optional-title { margin: 0; padding: 12px 16px 4px; font: var(--mat-sys-title-small); }
    .item { display: flex; width: 100%; min-height: 56px; gap: 14px; padding: 8px 16px; border: 0; background: transparent; color: inherit;
      font: var(--mat-sys-body-large); text-align: left; touch-action: manipulation; }
    .item:not(:disabled) { cursor: pointer; }
    .item:focus-visible { outline: 3px solid var(--mat-sys-primary); outline-offset: -3px; }
    .box { display: grid; width: 26px; height: 26px; flex: none; place-items: center; border: 2px solid var(--mat-sys-outline); border-radius: 7px; }
    .box mat-icon { width: 20px; height: 20px; }
    .label { min-width: 0; overflow-wrap: anywhere; }
    .is-packed .box { border-color: var(--bag); background: var(--bag); color: var(--lo-on-bag); }
    .is-packed .label { color: var(--mat-sys-on-surface-variant); text-decoration: line-through; }
    .actions { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
  `],
})
export class BagPageComponent implements OnInit {
  private readonly api = inject(TasksApiService)
  private readonly dialog = inject(MatDialog)
  private readonly snack = inject(MatSnackBar)
  private readonly router = inject(Router)
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id') ?? ''
  /** Ticks on their way: an answer is shown only once the last one is back, so quick ticks don't flicker. */
  private sending = 0
  readonly bag = signal<BagDto | null>(null)
  readonly busy = signal(false)
  readonly error = signal('')
  readonly progress = computed(() => { const bag = this.bag(); return bag ? packing(bag) : { done: 0, total: 0, percent: 0 } })
  readonly ticked = computed(() => this.bag()?.items.some(item => item.packed) ?? false)
  readonly sections = computed(() => [false, true]
    .map(optional => ({ optional, items: this.bag()?.items.filter(item => item.optional === optional) ?? [] }))
    .filter(section => section.items.length))
  readonly icon = bagIcon
  readonly color = bagColor
  readonly card = cardLabel

  async ngOnInit(): Promise<void> {
    try { this.bag.set(await firstValueFrom(this.api.bag(this.id))) }
    catch (error) { this.error.set(apiErrorMessage(error)) }
  }

  async tick(item: BagItemDto): Promise<void> {
    const packed = !item.packed
    this.show(item.id, packed)
    this.sending++
    let answer: BagDto | null = null
    try { answer = await firstValueFrom(this.api.setBagItemPacked(this.id, item.id, packed)) }
    catch (error) {
      this.show(item.id, !packed)
      this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 })
    }
    if (--this.sending === 0 && answer) this.bag.set(answer)
  }

  async reset(): Promise<void> {
    if (await this.act('reset')) this.snack.open('Sac réinitialisé', undefined, { duration: 4000 })
  }

  async archive(): Promise<void> {
    if (!await this.act('archive')) return
    this.snack.open('Sac archivé', undefined, { duration: 4000 })
    await this.router.navigate(['/tasks/bags'])
  }

  async restore(): Promise<void> {
    if (await this.act('restore')) this.snack.open('Sac restauré', undefined, { duration: 4000 })
  }

  /** The copy opens in its editor, to rename it at once. */
  async duplicate(): Promise<void> {
    this.busy.set(true)
    try {
      const copy = await firstValueFrom(this.api.bagAction(this.id, 'duplicate'))
      this.snack.open('Sac dupliqué', undefined, { duration: 4000 })
      await this.router.navigate(['/tasks/bags'])
      await firstValueFrom(openEditor<BagDialogComponent, BagDialogData, BagDto>(this.dialog, BagDialogComponent, { bag: copy }).afterClosed())
      await this.router.navigate(['/tasks/bag', copy.id])
    } catch (error) { this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 }) }
    finally { this.busy.set(false) }
  }

  async edit(bag: BagDto): Promise<void> {
    const saved = await firstValueFrom(openEditor<BagDialogComponent, BagDialogData, BagDto>(this.dialog, BagDialogComponent, { bag }).afterClosed())
    if (!saved) return
    this.bag.set(saved)
    this.snack.open('Sac enregistré', undefined, { duration: 4000 })
  }

  async print(bag: BagDto): Promise<void> {
    const printed = await firstValueFrom(openEditor<BagCardsDialogComponent, BagCardsDialogData, boolean>(this.dialog, BagCardsDialogComponent,
      { bags: [bag], selected: [bag.id] }).afterClosed())
    if (printed) await this.ngOnInit()
  }

  private show(itemId: string, packed: boolean): void {
    this.bag.update(bag => bag && { ...bag, items: bag.items.map(item => item.id === itemId ? { ...item, packed } : item) })
  }

  private async act(action: 'reset' | 'archive' | 'restore'): Promise<boolean> {
    this.busy.set(true)
    try { this.bag.set(await firstValueFrom(this.api.bagAction(this.id, action))); return true }
    catch (error) { this.snack.open(apiErrorMessage(error), undefined, { duration: 6000 }); return false }
    finally { this.busy.set(false) }
  }
}
