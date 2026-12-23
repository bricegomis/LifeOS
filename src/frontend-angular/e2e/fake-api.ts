import type { Page, Route } from '@playwright/test'

export const API = 'http://localhost:4311'
const SESSION_KEY = 'lifeos.auth.session'

interface Answer { status: number, body?: unknown, /** Served as it is, with its type (a picture). */ file?: { type: string, bytes: Buffer } }
/** Answers a request, given its JSON body and its query. */
type Handler = (body: unknown, query: URLSearchParams) => Answer

/** A LifeOS API in memory: an empty household with one supplement and one todo; a test overrides what it needs. */
export class FakeApi {
  readonly calls: string[] = []
  /** Every request fails as without network. */
  offline = false
  private readonly overrides = new Map<string, Handler>()

  on(request: string, answer: Handler): void { this.overrides.set(request, answer) }

  count(request: string): number { return this.calls.filter(call => call === request).length }

  async install(page: Page): Promise<void> {
    await page.route('**/config.js', route => route.fulfill({ contentType: 'text/javascript', body: `window.LIFEOS_CONFIG = ${JSON.stringify({ apiBaseUrl: API })};` }))
    await page.route(`${API}/**`, route => this.answer(route))
  }

  private async answer(route: Route): Promise<void> {
    const request = route.request()
    const headers = { 'access-control-allow-origin': '*', 'access-control-allow-headers': '*', 'access-control-allow-methods': '*' }
    if (request.method() === 'OPTIONS') return route.fulfill({ status: 204, headers })
    const key = `${request.method()} ${new URL(request.url()).pathname}`
    this.calls.push(key)
    if (this.offline) return route.abort('internetdisconnected')
    const { status, body, file } = this.overrides.get(key)?.(json(request.postData()), new URL(request.url()).searchParams) ?? { status: 200, body: this.usual(key) }
    if (file) return route.fulfill({ status, headers, contentType: file.type, body: file.bytes })
    await route.fulfill({ status, headers, contentType: 'application/json', body: JSON.stringify(body ?? {}) })
  }

  private usual(key: string): unknown {
    switch (key) {
      case 'GET /api/tasks/today': return {
        today: '2026-12-21', routines: [],
        todos: [{ id: 't1', title: 'Changer le filtre', dueOn: '2026-12-21', isLate: false, state: 'open', priority: 'normal', checklist: [], tags: [] }],
      }
      case 'GET /api/health/supplements': return {
        today: '2026-12-21',
        supplements: [{ id: 's1', name: 'Vitamine D', dose: 1, unit: 'gélule', moment: 'matin', isStopped: false, status: { active: true }, takenToday: false }],
      }
      case 'GET /api/reminders/notifications': return { unread: 0, items: [], pending: [] }
      case 'GET /api/account/garmin': return { state: 'ok', stateLabel: 'À jour', waitsForCode: false, lastSuccessAt: null }
      default: return []
    }
  }
}

function json(text: string | null): unknown {
  try { return JSON.parse(text ?? 'null') } catch { return text }
}

/** Signs in without Google: the session the app stores, valid for `minutes` (negative: to renew at once). */
export async function signIn(page: Page, now: Date, minutes: number): Promise<void> {
  const session = { accessToken: 'a', refreshToken: 'r', expiresAt: now.getTime() + minutes * 60_000, user: { id: 'u', email: 'test@example.com', name: 'Test' } }
  await page.goto('/config.js')
  await page.evaluate(([key, value]) => {
    localStorage.setItem(key!, value!)
    // The « Nouveautés » window was already closed on this device.
    localStorage.setItem('lifeos.release-notes.seen', '1000000')
  }, [SESSION_KEY, JSON.stringify(session)])
}

export const stored = (page: Page, key: string): Promise<string | null> => page.evaluate(name => localStorage.getItem(name), key)
export const storedSession = (page: Page): Promise<string | null> => stored(page, SESSION_KEY)

/** The app sent to the background, then brought back to the screen. */
export async function setVisible(page: Page, visible: boolean): Promise<void> {
  await page.evaluate(state => {
    Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => state })
    document.dispatchEvent(new Event('visibilitychange'))
  }, visible ? 'visible' : 'hidden')
}
