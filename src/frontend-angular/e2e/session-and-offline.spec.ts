import { expect, test } from '@playwright/test'
import { FakeApi, setVisible, signIn, stored, storedSession } from './fake-api'

const EVENING = new Date('2026-12-21T19:00:00+01:00')
const QUEUE = 'lifeos.offline.queue'
const READS = 'lifeos.offline.reads'

let api: FakeApi

test.beforeEach(async ({ page }) => {
  api = new FakeApi()
  await api.install(page)
  await page.clock.install({ time: EVENING })
})

test('an API restarting (502) keeps the session, which works again afterwards', async ({ page }) => {
  let up = false
  api.on('POST /connect/token', () => up ? { status: 200, body: { access_token: 'b', refresh_token: 'r2', expires_in: 3600 } } : { status: 502 })
  await signIn(page, EVENING, -5)
  await page.goto('/#/today')
  await expect.poll(() => api.count('POST /connect/token')).toBeGreaterThan(0)
  await expect(page.getByText('Vitamine D')).toBeVisible()
  expect(await storedSession(page)).toContain('"refreshToken":"r"')

  up = true
  await page.reload()
  await expect.poll(() => storedSession(page)).toContain('"refreshToken":"r2"')
})

test('a refused token ends the session on the sign-in page', async ({ page }) => {
  api.on('POST /connect/token', () => ({ status: 400, body: { error: 'invalid_grant' } }))
  await signIn(page, EVENING, -5)
  await page.goto('/#/today')
  await expect(page).toHaveURL(/#\/login\?redirect=%2Ftoday/)
  expect(await storedSession(page)).toBeNull()
})

test('a session renewed by another tab is used instead of the old token', async ({ page, context }) => {
  api.on('POST /connect/token', () => ({ status: 400, body: { error: 'invalid_grant' } }))
  await signIn(page, EVENING, 30)
  await page.goto('/#/today')
  await expect(page.getByText('Vitamine D')).toBeVisible()
  const other = await context.newPage()
  await api.install(other)
  await signIn(other, EVENING, 300)
  await page.clock.fastForward('01:00:00')
  const before = api.count('GET /api/tasks/today')
  await page.goto('/#/tasks')
  await expect.poll(() => api.count('GET /api/tasks/today')).toBeGreaterThan(before)
  expect(api.count('POST /connect/token')).toBe(0)
  expect(await storedSession(page)).not.toBeNull()
})

test('a tick made offline survives a 502 and is sent once the API answers', async ({ page }) => {
  const intake = 'POST /api/health/supplements/s1/intakes'
  await signIn(page, EVENING, 600)
  await page.goto('/#/today')
  const row = page.locator('app-check-row').filter({ hasText: 'Vitamine D' })
  await expect(row).toBeVisible()
  api.offline = true
  await row.getByRole('button').first().click()
  await expect.poll(() => stored(page, QUEUE)).toContain('Vitamine D')

  api.offline = false
  api.on(intake, () => ({ status: 502 }))
  const before = api.count(intake)
  await page.evaluate(() => window.dispatchEvent(new Event('online')))
  await expect.poll(() => api.count(intake)).toBeGreaterThan(before)
  await expect(page.getByText('Non enregistré')).toHaveCount(0)
  expect(await stored(page, QUEUE)).toContain('Vitamine D')

  api.on(intake, () => ({ status: 200 }))
  await setVisible(page, false)
  await setVisible(page, true)
  await expect.poll(() => stored(page, QUEUE)).toBe('[]')
})

test('a page left open reads the new day when it comes back', async ({ page }) => {
  await signIn(page, EVENING, 6000)
  await page.goto('/#/today')
  await expect(page.getByText('Vitamine D')).toBeVisible()
  const before = api.count('GET /api/tasks/today')
  await setVisible(page, false)
  api.on('GET /api/tasks/today', () => ({ status: 200, body: { today: '2026-12-22', todos: [], routines: [] } }))
  await page.clock.setSystemTime(new Date('2026-12-22T00:30:00+01:00'))
  await setVisible(page, true)
  await expect.poll(() => api.count('GET /api/tasks/today')).toBeGreaterThan(before)
  await expect(page.getByText('Mardi 22 décembre')).toBeVisible()
})

for (const path of ['/#/settings', '/#/settings/account']) {
  test(`signing out from ${path} leaves nothing of the account on the device`, async ({ page }) => {
    await page.setViewportSize({ width: 390, height: 844 })
    await signIn(page, EVENING, 600)
    await page.goto('/#/today')
    await expect.poll(() => stored(page, READS)).toContain('Vitamine D')
    await page.goto(path)
    await page.getByRole('button', { name: 'Déconnexion' }).click()
    await expect(page).toHaveURL(/#\/login/)
    expect(await stored(page, READS)).toBeNull()
    expect(await storedSession(page)).toBeNull()
  })
}

test.describe('on the phone', () => {
  test.use({ hasTouch: true, viewport: { width: 390, height: 844 } })

  test('a todo that could not be postponed is never announced as postponed', async ({ page }) => {
    api.on('GET /api/tasks/todos/t1', () => ({ status: 502 }))
    await signIn(page, EVENING, 600)
    await page.goto('/#/today')
    const row = page.locator('app-check-row').filter({ hasText: 'Changer le filtre' })
    await expect(row).toBeVisible()
    await row.evaluate(element => {
      const box = element.getBoundingClientRect()
      const touch = new Touch({ identifier: 1, target: element, clientX: box.x + 90, clientY: box.y + 20 })
      element.dispatchEvent(new TouchEvent('touchstart', { touches: [touch], bubbles: true }))
    })
    await page.locator('mat-dialog-container').getByRole('button', { name: /Demain/ }).click()
    await expect(page.locator('mat-snack-bar-container')).toContainText('502')
    await page.waitForTimeout(500)
    await expect(page.locator('mat-snack-bar-container')).not.toContainText('reporté')
  })
})
