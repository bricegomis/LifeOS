import { expect, type Page, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const TODAY = '2026-12-21'
const NOW = new Date(`${TODAY}T17:05:00+01:00`)

async function open(page: Page, path = '/today'): Promise<FakeApi> {
  const api = new FakeApi()
  const taken = new Set<string>()
  const supplement = (id: string, name: string, moment: string) => ({ id, name, dose: 1, unit: 'gelule', moment, isStopped: false, status: { active: true }, takenToday: taken.has(id) })
  api.on('GET /api/households/usages', () => ({ status: 200, body: { disabled: [], chosen: true } }))
  api.on('GET /api/health/supplements', () => ({ status: 200, body: { today: TODAY, supplements: [supplement('a', 'Zinc', 'matin'), supplement('b', 'Créatine', 'choix'), supplement('c', 'Glycine', 'soir')] } }))
  for (const id of ['a', 'b', 'c']) {
    api.on(`POST /api/health/supplements/${id}/intakes`, body => {
      if ((body as { taken: boolean }).taken) taken.add(id)
      else taken.delete(id)
      return { status: 200, body: {} }
    })
  }
  const entries: { id: string, quantity: number, loggedAt: string }[] = []
  const challenge = () => {
    const total = entries.reduce((sum, e) => sum + e.quantity, 0)
    return { challenge: { id: 'p', name: 'Pompes', unit: 'reps', isActive: true }, todayTotal: total, todayTarget: 20, reachedToday: total >= 20, streak: 0, todayEntries: entries }
  }
  api.on('GET /api/sport/challenges', () => ({ status: 200, body: [challenge()] }))
  api.on('POST /api/sport/challenges/p/entries', body => {
    entries.push({ id: `e${entries.length}`, quantity: (body as { quantity: number }).quantity, loggedAt: NOW.toISOString() })
    return { status: 200, body: challenge() }
  })
  await page.clock.install({ time: NOW })
  await api.install(page)
  await signIn(page, NOW, 60)
  await page.goto(`/#${path}`)
  return api
}

test('supplements are ticked all at once, stay in place, and one « Annuler » takes them back', async ({ page }) => {
  const api = await open(page)
  const due = page.getByRole('group', { name: 'À prendre' })
  await expect(page.getByRole('status').filter({ hasText: 'Encore 5 choses à faire' })).toBeVisible()
  await due.getByRole('button', { name: 'Tout cocher' }).click()
  await expect(due.getByRole('button', { name: /Zinc/ })).toHaveAttribute('aria-pressed', 'true')
  await expect(due.getByRole('button', { name: /Créatine/ })).toHaveAttribute('aria-pressed', 'true')
  await expect(page.getByRole('group', { name: 'Ce soir' }).getByRole('button', { name: /Glycine/ })).toHaveAttribute('aria-pressed', 'false')
  await expect(page.getByRole('button', { name: 'Fait aujourd’hui (2)' })).toBeVisible()
  expect(api.count('POST /api/health/supplements/c/intakes')).toBe(0)
  await page.getByRole('button', { name: 'Annuler' }).click()
  await expect(due.getByRole('button', { name: /Zinc/ })).toHaveAttribute('aria-pressed', 'false')
})

test('« Tout cocher » without network waits on the device', async ({ page }) => {
  const api = await open(page)
  await expect(page.getByRole('group', { name: 'À prendre' })).toBeVisible()
  api.offline = true
  await page.getByRole('group', { name: 'À prendre' }).getByRole('button', { name: 'Tout cocher' }).click()
  await expect(page.getByText(/2 coches en attente/)).toBeVisible()
  await expect(page.getByRole('button', { name: /^Zinc/ })).toHaveAttribute('aria-pressed', 'true')
})

test('a challenge takes its usual set from « + », another amount from its ring', async ({ page }) => {
  await open(page)
  await page.getByRole('button', { name: 'Ajouter 5 au défi « Pompes »' }).click()
  await page.getByRole('button', { name: 'Pompes : 5 sur 20. Autre quantité' }).click()
  await page.getByRole('spinbutton', { name: 'Répétitions' }).fill('15')
  await page.getByRole('dialog').getByRole('button', { name: 'Ajouter' }).click()
  await expect(page.getByRole('button', { name: 'Pompes : 20 sur 20. Autre quantité' })).toBeVisible()
  await expect(page.getByText('Défi « Pompes » atteint pour aujourd’hui')).toBeVisible()
})

test('the phone has one tab for the day, titled with the date, and an old notification still opens it', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 })
  await open(page, '/now')
  await expect(page).toHaveURL(/#\/today$/)
  await expect(page.locator('.top-title')).toHaveText('Lundi 21 décembre')
  await expect(page.getByRole('navigation', { name: 'Navigation principale' }).getByRole('button')).toHaveText(['Aujourd’hui', 'Semainier', 'Tâches', 'Sport', 'Plus'])
  // The app uses the device's font: the longest date is never cut, in a narrow or a wide one, and nothing is wider than the screen.
  for (const font of ['sans-serif', 'monospace']) {
    expect(await page.locator('.top-title').evaluate((element, family) => {
      element.style.fontFamily = family
      element.textContent = 'Mercredi 23 septembre'
      return element.scrollWidth <= element.clientWidth && element.scrollHeight <= element.clientHeight
    }, font), font).toBe(true)
  }
  expect(await page.locator('mat-sidenav-content').evaluate(element => element.scrollWidth <= element.clientWidth)).toBe(true)
})
