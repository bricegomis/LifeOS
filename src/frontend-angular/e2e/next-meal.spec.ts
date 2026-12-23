import { expect, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const TODAY = '2026-12-21', TOMORROW = '2026-12-22'
const now = new Date(`${TODAY}T14:00:00+01:00`)
const element = (text: string) => ({ kind: 'text', role: null, foodId: null, label: text, text, ready: false, readyNote: null, dish: null, share: null,
  quantity: null, unit: null, estimatedCost: null, estimateNote: null, cost: { source: 'none', amount: null, unitPrice: null, perUnit: null, productName: null, storeName: null, usual: false, missingPrices: [] } })
const meal = (id: string, date: string, moment: string, start: string, end: string, text: string) => ({
  id, date, moment, start, end, durationMinutes: 60, place: 'home', profileIds: [], nothing: false, nothingNote: null, note: null,
  elements: [element(text)], state: 'planned', proposalId: null, refuseReason: null, skipped: false, sessionOverlaps: [], workday: null, cost: null, dishUses: [],
})

/** The home pages show the next meal, nothing to tick, and its window opens there, not on the Semainier. */
for (const [path, viewport] of [['today', { width: 1360, height: 1000 }], ['now', { width: 390, height: 844 }]] as const) {
  test(`the next meal opens its window from « ${path} », and a past one is noted « pas pris »`, async ({ page }) => {
    const meals = [meal('l', TODAY, 'lunch', '12:30:00', '13:30:00', 'Lasagnes'), meal('d', TODAY, 'dinner', '19:00:00', '20:00:00', 'Soupe de courge, pain et fromage'),
      meal('b', TOMORROW, 'breakfast', '08:00:00', '09:00:00', 'Porridge')]
    const api = new FakeApi()
    api.on('GET /api/households/usages', () => ({ status: 200, body: { disabled: [], chosen: true } }))
    api.on('GET /api/households/members', () => ({ status: 200, body: { memberProfiles: [] } }))
    api.on('GET /api/planning/meals', (_, query) => ({ status: 200, body: meals.filter(m => m.date >= query.get('from')! && m.date <= query.get('to')!) }))
    api.on('POST /api/planning/meals/l/skipped', body => {
      meals[0]!.skipped = (body as { skipped: boolean }).skipped
      return { status: 200, body: meals[0] }
    })
    await page.setViewportSize(viewport)
    await page.clock.install({ time: now })
    await api.install(page)
    await signIn(page, now, 60)
    await page.goto(`/#/${path}`)

    const card = page.getByRole('region', { name: 'Repas' })
    const next = card.getByRole('button', { name: /Prochain repas · à 19 h/ })
    await expect(next).toContainText('Soupe de courge')
    await expect(card.getByRole('button', { name: /Ensuite · demain à 8 h/ })).toContainText('Porridge')
    await expect(page.getByRole('button', { name: /Marquer « (Lasagnes|Soupe)/ })).toHaveCount(0)

    await next.click()
    const dialog = page.getByRole('dialog')
    await expect(dialog.getByLabel('Début')).toHaveValue('19:00')
    await expect(page).toHaveURL(new RegExp(`#/${path}$`))
    await dialog.getByRole('button', { name: path === 'now' ? 'Fermer la fenêtre' : 'Annuler' }).click()

    await card.getByRole('button', { name: 'Autres repas du jour (1)' }).click()
    await card.getByRole('button', { name: /Lasagnes/ }).click()
    await dialog.getByRole('button', { name: 'Pas pris' }).click()
    await expect(card.getByRole('button', { name: /Lasagnes.*Pas pris/ })).toBeVisible()
    await expect(dialog).toHaveCount(0)

    await card.getByRole('button', { name: /Lasagnes/ }).click()
    await dialog.getByRole('button', { name: 'Finalement pris' }).click()
    await expect(card.getByRole('button', { name: /Lasagnes.*Pas pris/ })).toHaveCount(0)
  })
}
