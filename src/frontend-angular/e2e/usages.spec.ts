import { expect, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const NOW = new Date('2026-12-21T09:00:00Z')

test('a first connection chooses its usages, and what is off leaves the menu and closes its pages', async ({ page }) => {
  const api = new FakeApi()
  let usages = { disabled: [] as string[], chosen: false }
  api.on('GET /api/households/usages', () => ({ status: 200, body: usages }))
  api.on('PUT /api/households/usages', () => {
    usages = { disabled: ['sport'], chosen: true }
    return { status: 200, body: usages }
  })
  await page.clock.setFixedTime(NOW)
  await api.install(page)
  await signIn(page, NOW, 60)

  await page.goto('/#/today')
  await expect(page.getByRole('heading', { name: 'Que veux-tu faire avec LifeOS ?' })).toBeVisible()
  await page.getByRole('switch', { name: 'Sport' }).click()
  await page.getByRole('button', { name: /Commencer|Continuer|Valider/ }).click()
  await expect(page.locator('app-check-row').filter({ hasText: 'Changer le filtre' })).toBeVisible()
  await expect(page.getByRole('link', { name: 'Séances' })).toHaveCount(0)

  await page.goto('/#/sports')
  await expect(page.getByText('Cet usage est désactivé')).toBeVisible()
})
