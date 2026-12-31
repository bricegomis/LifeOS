import { expect, type Locator, type Page, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const MONDAY = '2026-12-21'
const now = new Date(`${MONDAY}T09:00:00+01:00`)
const HOUR = 64

const meal = {
  id: 'm1', date: MONDAY, moment: 'lunch', start: '12:30:00', end: '13:30:00', durationMinutes: 60, place: 'home', profileIds: [], nothing: false,
  nothingNote: null, note: null, state: 'planned', proposalId: null, refuseReason: null, skipped: false, sessionOverlaps: [], workday: null,
  elements: [{ kind: 'text', role: null, foodId: null, label: 'Dhal', text: null, ready: false, readyNote: null, dish: null, share: null, quantity: null, unit: null }],
}

/** The Semainier on the computer with one meal, Monday from 12:30 to 13:30; moves are read from the requests. */
async function openWeek(page: Page): Promise<Record<string, unknown>[]> {
  const api = new FakeApi()
  const moves: Record<string, unknown>[] = []
  api.on('GET /api/households/usages', () => ({ status: 200, body: { disabled: [], chosen: true } }))
  api.on(`GET /api/planning/sport-weeks/${MONDAY}`, () => ({ status: 404 }))
  api.on('GET /api/households/members', () => ({ status: 200, body: { memberProfiles: [] } }))
  api.on('GET /api/planning/meals', () => ({ status: 200, body: [meal] }))
  api.on('GET /api/sport/catalog', () => ({ status: 200, body: { sports: [{ code: 'running', label: 'Course à pied', hasDistance: true }], today: MONDAY } }))
  api.on('POST /api/planning/meals/m1/move', () => ({ status: 200, body: meal }))
  page.on('request', request => { if (request.method() === 'POST' && request.url().endsWith('/move')) moves.push(request.postDataJSON() as Record<string, unknown>) })
  await page.setViewportSize({ width: 1280, height: 1100 })
  await page.clock.setFixedTime(now)
  await api.install(page)
  await signIn(page, now, 60)
  await page.goto('/#/planning')
  await expect(page.getByText('Dhal')).toBeVisible()
  return moves
}

async function drag(page: Page, from: { x: number, y: number }, dx: number, dy: number): Promise<void> {
  await page.mouse.move(from.x, from.y)
  await page.mouse.down()
  await page.mouse.move(from.x + dx / 2, from.y + dy / 2, { steps: 4 })
  await page.mouse.move(from.x + dx, from.y + dy, { steps: 4 })
  await page.mouse.up()
}

async function boxOf(target: Locator): Promise<{ x: number, y: number, width: number, height: number }> {
  await target.scrollIntoViewIfNeeded()
  return (await target.boundingBox())!
}

test('a meal is dragged to another day and time, without opening it', async ({ page }) => {
  const moves = await openWeek(page)
  const column = await boxOf(page.locator('.day-col').first())
  const block = await boxOf(page.locator('.day-col').first().getByText('Dhal'))
  await drag(page, { x: block.x + 10, y: block.y + 5 }, column.width, HOUR)
  await expect.poll(() => moves).toEqual([{ date: '2026-12-22', start: '13:30:00', durationMinutes: 60 }])
  await expect(page.getByRole('dialog')).toHaveCount(0)
})

test('the bottom edge of a meal changes its duration', async ({ page }) => {
  const moves = await openWeek(page)
  const grip = await boxOf(page.locator('.grip.bottom').first())
  await drag(page, { x: grip.x + grip.width / 2, y: grip.y + grip.height / 2 }, 0, HOUR / 2)
  await expect.poll(() => moves).toEqual([{ date: MONDAY, start: '12:30:00', durationMinutes: 90 }])
})

test('a pull over an empty time adds a session of that length', async ({ page }) => {
  await openWeek(page)
  const slots = await boxOf(page.locator('.slots').nth(2))
  // From 7:00 to 8:15, on Wednesday; the calendar starts at 6:00.
  await drag(page, { x: slots.x + 20, y: slots.y + HOUR + 2 }, 0, HOUR)
  await page.getByRole('menuitem', { name: 'Séance' }).click()
  const dialog = page.locator('mat-dialog-container')
  await expect(dialog).toBeVisible()
  await expect(dialog.getByRole('combobox', { name: 'Jour' })).toHaveText(/mercredi 23/)
  await expect(dialog.getByRole('combobox', { name: 'Durée' })).toHaveText(/1 h 15/)
})
