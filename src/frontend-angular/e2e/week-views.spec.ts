import { expect, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const MONDAY = '2026-12-21'
const now = new Date(`${MONDAY}T09:00:00+01:00`)

const meal = (id: string, date: string, moment: string, start: string, end: string, label: string) => ({
  id, date, moment, start, end, durationMinutes: 60, place: 'home', profileIds: [], nothing: false, nothingNote: null, note: null, state: 'planned',
  proposalId: null, refuseReason: null, skipped: false, sessionOverlaps: [], workday: null, dishUses: [], cost: null,
  elements: [{ kind: 'text', role: null, foodId: null, label, text: null, ready: false, readyNote: null, dish: null, share: null, quantity: null, unit: null }],
})

test.use({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true })

test.beforeEach(async ({ page }) => {
  const api = new FakeApi()
  const meals = [meal('b', MONDAY, 'breakfast', '08:00:00', '09:00:00', 'Porridge'), meal('d', '2026-12-27', 'dinner', '18:30:00', '19:30:00', 'Soupe')]
  api.on('GET /api/households/usages', () => ({ status: 200, body: { disabled: [], chosen: true } }))
  api.on(`GET /api/planning/sport-weeks/${MONDAY}`, () => ({ status: 404 }))
  api.on('GET /api/households/members', () => ({ status: 200, body: { memberProfiles: [] } }))
  api.on('GET /api/planning/meals', () => ({ status: 200, body: meals }))
  api.on('GET /api/sport/catalog', () => ({ status: 200, body: { sports: [], today: MONDAY } }))
  await page.clock.setFixedTime(now)
  await api.install(page)
  await signIn(page, now, 60)
})

test('the « Repas » tab lists the whole week and opens a meal', async ({ page }) => {
  await page.goto('/#/planning')
  await page.getByRole('tab', { name: 'Repas' }).click()
  await expect(page.locator('.day')).toHaveCount(7)
  await expect(page.getByRole('button', { name: /Soupe/ })).toBeVisible()
  await page.getByRole('button', { name: /Porridge/ }).click()
  await expect(page.getByRole('dialog')).toBeVisible()
})

test('two fingers bring the whole day onto one screen', async ({ page }) => {
  await page.goto('/#/planning')
  await expect(page.getByText('Porridge')).toBeVisible()
  const column = page.locator('.day-col')
  const height = async () => (await column.boundingBox())!.height
  expect(await height()).toBe(15 * 160)
  const box = (await page.locator('mat-sidenav-content').boundingBox())!
  const touch = await page.context().newCDPSession(page)
  const fingers = (gap: number) => [{ x: 200, y: box.y + box.height / 2 - gap / 2, id: 1 }, { x: 200, y: box.y + box.height / 2 + gap / 2, id: 2 }]
  await touch.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: fingers(400) })
  for (const gap of [300, 200, 100, 40]) await touch.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: fingers(gap) })
  await touch.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] })
  await expect.poll(height).toBeLessThanOrEqual(box.height)
  await expect(page.getByRole('dialog')).toHaveCount(0)

  // Kept on the device, and the button goes back.
  await page.reload()
  await expect(page.getByText('Porridge')).toBeVisible()
  await expect.poll(height).toBeLessThanOrEqual(box.height)
  await page.locator('.calendar').scrollIntoViewIfNeeded()
  await page.screenshot({ path: 'dist/shots/day.png' })
  await page.getByRole('button', { name: 'Voir la journée entière' }).click()
  await expect.poll(height).toBe(15 * 160)
  await page.getByRole('tab', { name: 'Repas' }).click()
  await expect(page.locator('.day')).toHaveCount(7)
  await page.screenshot({ path: 'dist/shots/list.png' })
})
