import { Capacitor, registerPlugin } from '@capacitor/core'
import type { AppGroupWidgetSnapshot } from './native.models'

export function nativeBridgeStatus(): 'web' | 'available' | 'unavailable' {
  if (!Capacitor.isNativePlatform()) return 'web'
  return Capacitor.isPluginAvailable('LifeosNativeBridge') ? 'available' : 'unavailable'
}

export function requireNativeBridge(): void {
  if (nativeBridgeStatus() === 'unavailable') {
    throw new Error('Pont iOS LifeosNativeBridge non enregistré : synchronise puis reconstruis dans Xcode')
  }
}

export interface LifeosNativeBridgePlugin {
  saveWidgetSnapshot(options: { snapshot: AppGroupWidgetSnapshot }): Promise<void>
  clearWidgetSnapshot(): Promise<void>
  reloadWidgetTimelines(): Promise<void>
  /** Keeps the screen on, or lets it sleep again (guided run of a sport routine). */
  setKeepAwake(options: { enabled: boolean }): Promise<void>
}

export const LifeosNativeBridge = registerPlugin<LifeosNativeBridgePlugin>('LifeosNativeBridge', {
  web: {
    async saveWidgetSnapshot(options: { snapshot: AppGroupWidgetSnapshot }) {
      if (typeof localStorage !== 'undefined') {
        localStorage.setItem('lifeos.native.widgetSnapshot', JSON.stringify(options.snapshot))
      }
    },
    async clearWidgetSnapshot() {
      if (typeof localStorage !== 'undefined') {
        localStorage.removeItem('lifeos.native.widgetSnapshot')
      }
    },
    async reloadWidgetTimelines() {
      // no-op on web
    },
    async setKeepAwake() {
      // the web uses the Screen Wake Lock API instead
    },
  },
})
