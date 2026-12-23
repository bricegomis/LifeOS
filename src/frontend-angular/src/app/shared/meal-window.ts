import { InjectionToken } from '@angular/core'

/**
 * Opens the window of a planned meal from a page outside the Semainier (the home pages) and tells whether something changed.
 * `app.config.ts` provides it from the planning module, loaded on demand: modules do not import each other (ADR 0009).
 */
export const MEAL_WINDOW = new InjectionToken<(meal: { id: string, date: string }) => Promise<boolean>>('MEAL_WINDOW')
