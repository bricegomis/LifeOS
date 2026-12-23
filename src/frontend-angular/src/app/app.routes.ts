import { inject } from '@angular/core'
import { CanActivateChildFn, CanActivateFn, Router, Routes } from '@angular/router'
import { AuthService } from '@/app/core/auth/auth.service'
import { LastRouteService } from '@/app/core/navigation/last-route.service'
import { LoginPageComponent } from '@/app/login/login-page.component'
import { AppLayoutComponent } from '@/app/shell/app-layout.component'
import { HANDSET_QUERY } from '@/app/shared/ui/breakpoints'
import { isPageOn } from '@/app/core/usages/usages'
import { UsagesService } from '@/app/core/usages/usages.service'

const requireAuthentication: CanActivateFn = async (_route, state) => {
  const auth = inject(AuthService)
  const router = inject(Router)
  // inject() only works before the first await.
  const lastRoute = inject(LastRouteService)

  await auth.ensureReady()
  if (!auth.authenticated()) return router.createUrlTree(['/login'], { queryParams: { redirect: state.url } })
  // Back from the sign-in page: go where the user was heading; otherwise an installed app
  // reopened on its start address goes back to the page left last.
  const launchTarget = lastRoute.takeLaunchTarget()
  const returnPath = auth.takeReturnPath() ?? launchTarget
  return returnPath && returnPath !== '/' && returnPath !== state.url ? router.parseUrl(returnPath) : true
}

/** The first opening asks for the usages, and a page of a switched-off one says so (ADR 0044). */
const requireUsage: CanActivateChildFn = async (_route, state) => {
  const router = inject(Router)
  // inject() only works before the first await.
  const usages = inject(UsagesService)

  await usages.ensureLoaded()
  if (usages.mustChoose()) return router.createUrlTree(['/welcome'])
  return isPageOn(state.url, usages.off()) ? true : router.createUrlTree(['/disabled'], { queryParams: { to: state.url } })
}

export const routes: Routes = [
  { path: 'login', component: LoginPageComponent },
  {
    path: 'welcome',
    canActivate: [requireAuthentication],
    loadComponent: () => import('@/app/welcome/welcome-page.component').then(module => module.WelcomePageComponent),
  },
  {
    path: '',
    component: AppLayoutComponent,
    canActivate: [requireAuthentication],
    canActivateChild: [requireUsage],
    children: [
      // The phone opens on « Maintenant » (ADR 0024), the computer on the whole day.
      { path: '', pathMatch: 'full', redirectTo: () => globalThis.matchMedia?.(HANDSET_QUERY).matches ? 'now' : 'today' },
      { path: 'now', loadComponent: () => import('@/app/today/now-page.component').then(module => module.NowPageComponent) },
      // The day at a glance, read from the Sport and Health endpoints (ADR 0019); the planner's future home.
      { path: 'today', loadComponent: () => import('@/app/today/today-page.component').then(module => module.TodayPageComponent) },
      // Food module: recipes, foods, needs, products and prices, stores, tickets.
      { path: '', loadChildren: () => import('@/app/food/food.routes').then(module => module.FOOD_ROUTES) },
      // Sport module: today, history, progress, settings (ADR 0013).
      { path: 'sports', loadChildren: () => import('@/app/sports/sports.routes').then(module => module.SPORT_ROUTES) },
      // Tasks module: today, all tasks, one page per todo (ADR 0017).
      { path: 'tasks', loadChildren: () => import('@/app/tasks/tasks.routes').then(module => module.TASK_ROUTES) },
      // Notes module: private to its account (ADR 0046).
      { path: 'notes', loadChildren: () => import('@/app/notes/notes.routes').then(module => module.NOTES_ROUTES) },
      // Health module: private to its account (ADR 0018).
      { path: 'health', loadChildren: () => import('@/app/health/health.routes').then(module => module.HEALTH_ROUTES) },
      // Budget module: private to its account, reads published contracts (ADR 0020).
      { path: 'budget', loadChildren: () => import('@/app/budget/budget.routes').then(module => module.BUDGET_ROUTES) },
      // Reading module: books read, to read or set aside (ADR 0022).
      { path: 'reading', loadChildren: () => import('@/app/reading/reading.routes').then(module => module.READING_ROUTES) },
      // Films and series module: seen, watching, to watch or set aside, followed episode by episode (ADR 0025).
      { path: 'screen', loadChildren: () => import('@/app/screen/screen.routes').then(module => module.SCREEN_ROUTES) },
      // Semainier: the week's meals proposed by Claude (ADR 0035).
      { path: 'planning', loadChildren: () => import('@/app/planning/planning.routes').then(module => module.PLANNING_ROUTES) },
      { path: 'games', loadChildren: () => import('@/app/games/games.routes').then(module => module.GAMES_ROUTES) },
      { path: 'video-games', loadChildren: () => import('@/app/video-games/video-games.routes').then(module => module.VIDEO_GAMES_ROUTES) },
      // The computer's side panel (ADR 0023): a todo, a household routine or a supplement next to the list.
      { path: 'todo/:id', outlet: 'panel', loadComponent: () => import('@/app/tasks/todo-page.component').then(module => module.TodoPageComponent) },
      { path: 'routine/:id', outlet: 'panel', loadComponent: () => import('@/app/tasks/routine-page.component').then(module => module.RoutinePageComponent) },
      { path: 'supplement/:id', outlet: 'panel', loadComponent: () => import('@/app/health/supplement-page.component').then(module => module.SupplementPageComponent) },
      { path: 'notifications', loadComponent: () => import('@/app/household/notifications-page.component').then(module => module.NotificationsPageComponent) },
      { path: 'notifications/:id', loadComponent: () => import('@/app/household/notification-page.component').then(module => module.NotificationPageComponent) },
      { path: 'disabled', loadComponent: () => import('@/app/shell/usage-off-page.component').then(module => module.UsageOffPageComponent) },
      // Paramètres: a summary of six groups, each its own page (2026-12-15).
      {
        path: 'settings',
        loadComponent: () => import('@/app/household/settings-page.component').then(module => module.SettingsPageComponent),
        children: [
          { path: 'usages', loadComponent: () => import('@/app/household/settings-usages.component').then(module => module.SettingsUsagesComponent) },
          { path: 'household', loadComponent: () => import('@/app/household/settings-household.component').then(module => module.SettingsHouseholdComponent) },
          { path: 'notifications', loadComponent: () => import('@/app/household/reminders-settings.component').then(module => module.RemindersSettingsComponent) },
          { path: 'calendar', loadComponent: () => import('@/app/household/settings-calendar.component').then(module => module.SettingsCalendarComponent) },
          { path: 'assistant', loadComponent: () => import('@/app/household/settings-assistant.component').then(module => module.SettingsAssistantComponent) },
          { path: 'account', loadComponent: () => import('@/app/household/settings-account.component').then(module => module.SettingsAccountComponent) },
          { path: '', pathMatch: 'full', children: [] },
          { path: '**', redirectTo: '' },
        ],
      },
      // Old links keep working.
      { path: 'articles', pathMatch: 'full', redirectTo: 'products' },
      { path: 'library', pathMatch: 'full', redirectTo: 'foods' },
      { path: 'planner', pathMatch: 'full', redirectTo: 'planning' },
    ],
  },
  { path: '**', redirectTo: '' },
]
