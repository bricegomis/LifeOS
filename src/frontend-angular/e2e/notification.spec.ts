import { expect, test, type Page } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const NOW = new Date('2026-12-21T09:00:00Z')
const MESSAGE = { id: 'n1', kind: 'claude', title: 'Demain : bureau', body: 'Prépare ton sac\nSors les poubelles', url: '#/tasks/all', sentAt: '2026-12-20T19:00:00Z', read: false }

/** A signed-in phone whose bell holds one unread message. */
async function phone(page: Page): Promise<FakeApi> {
  const api = new FakeApi()
  api.on('GET /api/reminders/notifications', () => ({ status: 200, body: { unread: 1, items: [MESSAGE], pending: [] } }))
  await page.setViewportSize({ width: 390, height: 844 })
  await page.clock.setFixedTime(NOW)
  await api.install(page)
  await signIn(page, NOW, 60)
  return api
}

test('a notification tapped on the device opens its whole message, then its page', async ({ page }) => {
  const api = await phone(page)
  await page.goto('/#/notifications/n1')
  await expect(page.getByRole('heading', { name: 'Demain : bureau' })).toBeVisible()
  await expect(page.getByText('Sors les poubelles')).toBeVisible()
  await expect(page.getByText('Message de Claude · Hier à 20:00')).toBeVisible()
  await expect.poll(() => api.count('POST /api/reminders/notifications/n1/read')).toBeGreaterThan(0)
  await page.getByRole('link', { name: 'Ouvrir Tâches' }).click()
  await expect(page).toHaveURL(/#\/tasks\/all$/)
})

test('the bell opens the message, and says when it is gone or cannot be read', async ({ page }) => {
  const api = await phone(page)
  await page.goto('/#/notifications')
  await page.getByRole('link', { name: /Demain : bureau/ }).click()
  await expect(page).toHaveURL(/#\/notifications\/n1$/)
  await expect(page.getByRole('heading', { name: 'Demain : bureau' })).toBeVisible()

  await page.goto('/#/notifications/old')
  await expect(page.getByText('Cette notification n’existe plus')).toBeVisible()

  api.offline = true
  await page.goto('/#/notifications/other')
  await expect(page.getByText('Impossible de charger la notification.')).toBeVisible()
  api.offline = false
  await page.getByRole('button', { name: 'Réessayer' }).click()
  await expect(page.getByText('Cette notification n’existe plus')).toBeVisible()
})

/** A phone whose bell forgets the message once deleted and has it again once restored, as the API does. */
async function phoneWithDeletion(page: Page): Promise<FakeApi> {
  const api = await phone(page)
  let deleted = false
  api.on('GET /api/reminders/notifications', () => ({ status: 200, body: deleted ? { unread: 0, items: [], pending: [] } : { unread: 1, items: [MESSAGE], pending: [] } }))
  api.on('DELETE /api/reminders/notifications/n1', () => { deleted = true; return { status: 204 } })
  api.on('POST /api/reminders/notifications/n1/restore', () => { deleted = false; return { status: 204 } })
  return api
}

/** A finger pulling the message's row to the left by `distance` px. */
async function swipeLeft(page: Page, distance: number): Promise<void> {
  const box = (await page.locator('.received').boundingBox())!
  const [x, y] = [box.x + box.width - 80, box.y + box.height / 2]
  const touch = await page.context().newCDPSession(page)
  await touch.send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: [{ x, y }] })
  for (let step = 1; step <= 5; step++) await touch.send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: [{ x: x - distance * step / 5, y }] })
  await touch.send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] })
}

test.describe('deleting', () => {
  test.use({ hasTouch: true })

  test('a swipe to the left deletes the message, « Annuler » brings it back', async ({ page }) => {
    const api = await phoneWithDeletion(page)
    await page.goto('/#/notifications')
    const row = page.getByRole('link', { name: /Demain : bureau/ })
    await expect(row).toBeVisible()
    await swipeLeft(page, 40)
    await expect(row).toBeVisible()
    expect(api.count('DELETE /api/reminders/notifications/n1')).toBe(0)

    await swipeLeft(page, 130)
    await expect(row).toHaveCount(0)
    await expect(page).toHaveURL(/#\/notifications$/)
    expect(api.count('DELETE /api/reminders/notifications/n1')).toBe(1)
    await page.getByRole('button', { name: 'Annuler' }).click()
    await expect(row).toBeVisible()
  })

  test('the bin deletes from the list and from the message, and a refusal keeps it', async ({ page }) => {
    const api = await phoneWithDeletion(page)
    await page.goto('/#/notifications/n1')
    await page.getByRole('button', { name: 'Supprimer' }).click()
    await expect(page).toHaveURL(/#\/notifications$/)
    await expect(page.getByText('Notification supprimée')).toBeVisible()
    await expect(page.getByText('Aucune notification.')).toBeVisible()
    await page.getByRole('button', { name: 'Annuler' }).click()

    api.on('DELETE /api/reminders/notifications/n1', () => ({ status: 500 }))
    await page.getByRole('button', { name: 'Supprimer « Demain : bureau »' }).click()
    await expect.poll(() => api.count('DELETE /api/reminders/notifications/n1')).toBe(2)
    await expect(page.getByRole('link', { name: /Demain : bureau/ })).toBeVisible()
  })
})
