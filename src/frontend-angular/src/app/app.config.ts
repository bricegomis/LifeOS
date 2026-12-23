import { ApplicationConfig, inject, Injector, isDevMode, provideZonelessChangeDetection } from '@angular/core'
import { provideServiceWorker } from '@angular/service-worker'
import { Capacitor } from '@capacitor/core'
import { NavigationError, provideRouter, withComponentInputBinding, withHashLocation, withNavigationErrorHandler } from '@angular/router'
import { provideHttpClient, withInterceptors } from '@angular/common/http'
import { routes } from '@/app/app.routes'
import { bearerInterceptor } from '@/app/core/api/auth.interceptor'
import { pendingInterceptor } from '@/app/core/api/pending-requests'
import { MEAL_WINDOW } from '@/app/shared/meal-window'
import { provideLifeosIcons } from '@/app/shared/ui/icons'
import { isStaleBuildError, mayReloadForStaleBuild, STALE_RELOAD_KEY } from '@/app/core/navigation/stale-build'

/** A page of a previous build could not be loaded (after a deploy): reload on the page asked for, to get the new build. */
function reloadOnStaleBuild(event: NavigationError): void {
  if (!isStaleBuildError(event.error)) return
  try {
    const now = Date.now()
    if (!mayReloadForStaleBuild(sessionStorage.getItem(STALE_RELOAD_KEY), now)) return
    sessionStorage.setItem(STALE_RELOAD_KEY, String(now))
  } catch { /* storage blocked: still reload, the browser keeps the target in the address */ }
  window.location.hash = event.url
  window.location.reload()
}

export const appConfig: ApplicationConfig = {
  providers: [
    // No zone.js: change detection follows signals, template events and async results set in signals.
    provideZonelessChangeDetection(),
    provideRouter(routes, withHashLocation(), withComponentInputBinding(), withNavigationErrorHandler(reloadOnStaleBuild)),
    provideHttpClient(withInterceptors([pendingInterceptor, bearerInterceptor])),
    provideLifeosIcons(),
    // The home pages open a meal's window without importing the planning module, which loads on the first tap.
    {
      provide: MEAL_WINDOW,
      useFactory: () => {
        const injector = inject(Injector)
        return async (meal: { id: string, date: string }) =>
          injector.get((await import('@/app/planning/meal-window')).MealWindowService).open(meal.id, meal.date)
      },
    },
    // The web app opens without network and receives notifications (ADR 0024); not in the Capacitor app.
    provideServiceWorker('ngsw-worker.js', {
      enabled: !isDevMode() && !Capacitor.isNativePlatform(),
      registrationStrategy: 'registerWhenStable:30000',
    }),
  ],
}
