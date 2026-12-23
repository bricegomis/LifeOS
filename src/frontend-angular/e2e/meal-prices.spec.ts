import { expect, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const MONDAY = '2026-12-21'
const now = new Date(`${MONDAY}T09:00:00+01:00`)

const cost = { source: 'none', amount: null, unitPrice: null, perUnit: null, productName: null, storeName: null, usual: false, missingPrices: [] }
const element = { kind: 'text', role: null, foodId: null, label: null, text: null, ready: false, readyNote: null, dish: null, share: null,
  quantity: null, unit: null, estimatedCost: null, estimateNote: null, cost }
const sardines = { ...element, kind: 'food', foodId: 'f1', label: 'Sardines', quantity: 135, unit: 'g',
  cost: { ...cost, source: 'computed', amount: 3.36, unitPrice: 24.89, perUnit: 'kg', productName: 'Sardines bio', storeName: 'Biocoop', usual: true } }
const rice = { ...element, label: 'Riz', estimatedCost: 0.35, estimateNote: 'environ 80 g cru', cost: { ...cost, source: 'estimated', amount: 0.35 } }
const meal = {
  id: 'm1', date: MONDAY, moment: 'lunch', start: '12:30:00', end: '13:30:00', durationMinutes: 60, place: 'home', profileIds: [], nothing: false,
  nothingNote: null, note: null, state: 'planned', proposalId: null, refuseReason: null, skipped: false, sessionOverlaps: [], workday: null,
  elements: [sardines, rice], cost: { total: 3.71, computed: 3.36, estimated: 0.35, unpriced: 0 }, dishUses: [],
}

test('a meal shows its price, and a free text made precise becomes computed (ADR 0047)', async ({ page }) => {
  const api = new FakeApi()
  api.on('GET /api/households/usages', () => ({ status: 200, body: { disabled: [], chosen: true } }))
  api.on(`GET /api/planning/sport-weeks/${MONDAY}`, () => ({ status: 404 }))
  api.on('GET /api/households/members', () => ({ status: 200, body: { memberProfiles: [] } }))
  api.on('GET /api/planning/meals', () => ({ status: 200, body: [meal] }))
  api.on('GET /api/food/foods', () => ({ status: 200, body: [{ id: 'f1', name: 'Sardines', referenceUnit: '100 g' }, { id: 'f2', name: 'Riz basmati', referenceUnit: '100 g' }] }))
  api.on('POST /api/planning/meal-prices', () => ({ status: 200, body: [sardines.cost,
    { ...cost, source: 'computed', amount: 0.21, unitPrice: 2.59, perUnit: 'kg', productName: 'Riz basmati 1 kg', storeName: 'Biocoop' }] }))
  api.on('PUT /api/planning/meals/m1', () => ({ status: 200, body: meal }))
  await page.setViewportSize({ width: 1360, height: 1000 })
  await page.clock.setFixedTime(now)
  await api.install(page)
  await signIn(page, now, 60)
  await page.goto('/#/planning')
  await expect(page.getByText('Repas de la semaine :')).toContainText('environ 3,71 €')
  await expect(page.getByText('3,36 € calculés, 0,35 € estimés')).toBeVisible()

  await page.getByRole('button', { name: /Sardines, Riz/ }).click()
  await page.getByRole('button', { name: /^Sardines/ }).click()
  await expect(page.getByText('135 g × 24,89 €/kg · Sardines bio, Biocoop')).toBeVisible()
  await page.getByRole('button', { name: /^Riz/ }).click()
  await expect(page.getByText('environ 80 g cru')).toBeVisible()
  await page.getByLabel('Remplacer par un aliment').fill('riz')
  await page.getByRole('option', { name: 'Riz basmati' }).click()
  await page.getByLabel('Quantité, Riz basmati').fill('80')
  await expect(page.getByText('80 g × 2,59 €/kg')).toBeVisible()
  await expect(page.getByText('Prix du repas')).toBeVisible()

  const saved = page.waitForRequest(request => request.method() === 'PUT' && request.url().endsWith('/planning/meals/m1'))
  await page.getByRole('button', { name: 'Enregistrer' }).click()
  const sent = (await saved).postDataJSON() as { elements: Record<string, unknown>[] }
  expect(sent.elements[1]).toMatchObject({ kind: 'food', foodId: 'f2', quantity: 80, unit: 'g', estimatedCost: null })
})
