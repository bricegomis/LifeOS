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
