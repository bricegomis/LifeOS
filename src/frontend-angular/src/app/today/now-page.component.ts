import { Component, computed, DestroyRef, inject, OnInit, signal, viewChild } from '@angular/core'
import { MatButtonModule } from '@angular/material/button'
import { MatIconModule } from '@angular/material/icon'
import { RouterLink } from '@angular/router'
import { firstValueFrom } from 'rxjs'
import { DayService } from '@/app/core/navigation/day.service'
import { LifeosApiService } from '@/app/core/api/lifeos-api.service'
import { UsagesService } from '@/app/core/usages/usages.service'
import { sportIcon } from '@/app/shared/ui/sport-icons'
import { MOMENT_GREETING, momentAt, nowSections, nowTiles } from './now-rules'
import { TodayAgendaComponent } from './today-agenda.component'
import { nightLine, type TodayNight } from './today-rules'

/**
 * « Maintenant » (ADR 0024), the phone's first tab: the present moment in big tiles (the meal of now with the next one,
 * ADR 0035, the sport session of now or next, ADR 0036, the routine to start, the challenge, the supplements of this moment, the night), then what is late and what remains from now
 * on, with the same rows and gestures as « Aujourd'hui ». The full day stays one tap away.
 */
@Component({
  selector: 'app-now-page',
  standalone: true,
  imports: [MatButtonModule, MatIconModule, RouterLink, TodayAgendaComponent],
  template: `
    <div class="lo-page now">
      <header class="lo-page-head">
        <div class="lo-page-title"><h1>{{ greeting() }}</h1>
          @if (health() && night()) { <p class="lo-intro">{{ night() }}</p> }</div>
      </header>

      <div class="tiles">
        @if (tiles().routine; as r) {
          <a class="tile is-main" [routerLink]="r.link + '/run'">
            <mat-icon svgIcon="play_arrow" /><strong>{{ r.title }}</strong><span>{{ r.inProgress ? 'Continuer' : 'Démarrer' }} · {{ r.sub }}</span></a>
        }
        @if (tiles().meal; as m) {
          <div class="tile">
            <mat-icon svgIcon="restaurant" /><strong>{{ m.item.title }}</strong><span>{{ m.when }}</span>
            @if (m.next) { <span>{{ m.next }}</span> }
            <button mat-flat-button type="button" class="tonal" (click)="agenda()?.check(m.item)"><mat-icon svgIcon="check" />Mangé</button>
          </div>
        }
        @if (tiles().session; as t) {
          <div class="tile">
            <mat-icon [svgIcon]="icon(t.item.sport)" /><strong>{{ t.item.title }}</strong><span>{{ t.when }}</span>
            <button mat-flat-button type="button" class="tonal" (click)="agenda()?.check(t.item)"><mat-icon svgIcon="check" />Faite</button>
          </div>
        }
        @if (tiles().challenge; as c) {
          <div class="tile">
            <mat-icon svgIcon="local_fire_department" /><strong>{{ c.title }}</strong><span>{{ c.sub }}</span>
            <button mat-flat-button type="button" class="tonal" (click)="agenda()?.quickSet(c)">+{{ agenda()?.quickAmount(c) }}</button>
          </div>
        }
        @if (tiles().supplements.total) {
          <div class="tile">
            <mat-icon svgIcon="medication" /><strong>Prises du moment</strong>
            <span>{{ tiles().supplements.left ? tiles().supplements.left + ' à prendre sur ' + tiles().supplements.total : 'Toutes prises' }}</span>
          </div>
        }
        @if (health()) {
          <a class="tile" routerLink="/health/sleep">
            <mat-icon svgIcon="bedtime" /><strong>Nuit</strong><span>{{ night() || 'Pas de données' }}</span></a>
        }
      </div>

      <app-today-agenda [only]="sections()" />
      <a mat-stroked-button class="day-link" routerLink="/today"><mat-icon svgIcon="today" />Toute la journée</a>
    </div>
  `,
  styles: [`
    .tiles { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; }
    .tile {
      display: flex; min-width: 0; min-height: 104px; flex-direction: column; gap: 4px; padding: 14px; border: 1px solid var(--mat-sys-outline-variant);
      border-radius: 16px; background: var(--mat-sys-surface-container-low); color: var(--mat-sys-on-surface); text-decoration: none;
    }
    .tile mat-icon { color: var(--mat-sys-primary); }
    .tile strong { overflow: hidden; font: var(--mat-sys-title-medium); text-overflow: ellipsis; white-space: nowrap; }
    .tile span { color: var(--mat-sys-on-surface-variant); font: var(--mat-sys-body-small); }
    .tile button { align-self: flex-start; margin-top: auto; }
    .tile.is-main { background: var(--mat-sys-primary-container); color: var(--mat-sys-on-primary-container); border-color: transparent; }
    .tile.is-main mat-icon, .tile.is-main span { color: inherit; }
    .tonal { --mat-button-filled-container-color: var(--mat-sys-secondary-container); --mat-button-filled-label-text-color: var(--mat-sys-on-secondary-container); }
    .day-link { align-self: center; }
  `],
})
export class NowPageComponent implements OnInit {
  private readonly api = inject(LifeosApiService)
  private readonly usages = inject(UsagesService)
  readonly health = computed(() => !this.usages.off().has('health'))
  private readonly destroyRef = inject(DestroyRef)
  readonly agenda = viewChild(TodayAgendaComponent)
  private readonly now = signal(new Date())
  private readonly wellness = signal<(TodayNight & { date: string })[]>([])
  private readonly day = inject(DayService)
  readonly time = computed(() => new Intl.DateTimeFormat('fr-FR', { timeZone: 'Europe/Paris', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' }).format(this.now()))
  readonly moment = computed(() => momentAt(this.time()))
  readonly greeting = computed(() => MOMENT_GREETING[this.moment()])
  readonly sections = computed(() => nowSections(this.moment()))
  readonly tiles = computed(() => nowTiles(this.agenda()?.items() ?? [], this.moment(), this.time()))
  readonly icon = (sport: string | undefined) => sportIcon(sport ?? '')
  readonly night = computed(() => nightLine(this.wellness().find(day => day.date === this.day.today()) ?? null))

  constructor() { this.day.onReload(() => { this.now.set(new Date()); return this.loadNight() }) }

  async ngOnInit(): Promise<void> {
    // The moment moves on while the page stays open.
    const timer = setInterval(() => this.now.set(new Date()), 60_000)
    this.destroyRef.onDestroy(() => clearInterval(timer))
    await this.loadNight()
  }

  private async loadNight(): Promise<void> {
    if (!this.health()) return
    const today = this.day.today()
    try { this.wellness.set(await firstValueFrom(this.api.get<(TodayNight & { date: string })[]>('/health/wellness', { from: today, to: today }))) }
    catch { /* the night tile says there is no data */ }
  }
}
