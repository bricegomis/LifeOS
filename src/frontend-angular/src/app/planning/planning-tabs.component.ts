import { Component, computed, inject } from '@angular/core'
import { MatTabsModule } from '@angular/material/tabs'
import { RouterLink, RouterLinkActive } from '@angular/router'
import { UsagesService } from '@/app/core/usages/usages.service'

/** The pages of the Semainier: the week's calendar, its meals as a list, and its review (ADR 0048). */
@Component({
  selector: 'app-planning-tabs',
  standalone: true,
  imports: [MatTabsModule, RouterLink, RouterLinkActive],
  template: `
    <nav mat-tab-nav-bar mat-stretch-tabs="false" [tabPanel]="panel" aria-label="Pages du Semainier">
      <a mat-tab-link routerLink="/planning" routerLinkActive #week="routerLinkActive" [routerLinkActiveOptions]="{ exact: true }" [active]="week.isActive">Semaine</a>
      @if (food()) { <a mat-tab-link routerLink="/planning/meals" routerLinkActive #meals="routerLinkActive" [active]="meals.isActive">Repas</a> }
      <a mat-tab-link routerLink="/planning/review" routerLinkActive #review="routerLinkActive" [active]="review.isActive">Bilan</a>
    </nav>
    <mat-tab-nav-panel #panel />
  `,
})
export class PlanningTabsComponent {
  private readonly usages = inject(UsagesService)
  readonly food = computed(() => !this.usages.off().has('food'))
}
