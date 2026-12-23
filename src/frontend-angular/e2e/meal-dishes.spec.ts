import { expect, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const MONDAY = '2026-12-21', TUESDAY = '2026-12-22'
const now = new Date(`${MONDAY}T09:00:00+01:00`)
const cost = { source: 'computed', amount: 4.2, unitPrice: null, perUnit: null, productName: null, storeName: null, usual: false, missingPrices: [] }
const lasagne = { id: 'd1', name: 'Lasagnes', recipeId: 'r1', ingredients: [
  { foodId: 'beef', name: 'Bœuf haché 5 % de matière grasse', quantity: 400, unit: 'g' }, { foodId: 'milk', name: 'Lait demi-écrémé', quantity: 500, unit: 'ml' }] }
const dish = { kind: 'dish', role: null, foodId: null, label: 'Lasagnes', text: null, ready: false, readyNote: null, dish: lasagne, share: 0.5,
  quantity: null, unit: null, estimatedCost: null, estimateNote: null, cost }
const fruit = { ...dish, kind: 'food', foodId: 'fruit', label: 'Clémentine', dish: null, share: null, quantity: 3, unit: 'pièce', cost: { ...cost, amount: 0.9 } }
const meal = (id: string, date: string, elements: unknown[], dishUses: unknown[]) => ({
  id, date, moment: 'dinner', start: '18:30:00', end: '19:30:00', durationMinutes: 60, place: 'home', profileIds: [], nothing: false, nothingNote: null, note: null,
  elements, state: 'planned', proposalId: null, refuseReason: null, skipped: false, sessionOverlaps: [], workday: null,
  cost: { total: 5.1, computed: 5.1, estimated: 0, unpriced: 0 }, dishUses,
})

/** ADR 0049: names in the week, and the whole dish in the window, shared by two meals. */
for (const viewport of [{ width: 1360, height: 1000 }, { width: 390, height: 844 }]) {
  test(`a dish is doubled and its share changed in the meal window (${viewport.width} px)`, async ({ page }) => {
    const monday = meal('m1', MONDAY, [dish, fruit], [{ dishId: 'd1', mealId: 'm2', date: TUESDAY, moment: 'dinner', share: 0.25 }])
    const api = new FakeApi()
    api.on('GET /api/households/usages', () => ({ status: 200, body: { disabled: [], chosen: true } }))
    api.on(`GET /api/planning/sport-weeks/${MONDAY}`, () => ({ status: 404 }))
    api.on('GET /api/households/members', () => ({ status: 200, body: { memberProfiles: [] } }))
    api.on('GET /api/planning/meals', () => ({ status: 200, body: [monday, meal('m2', TUESDAY, [{ ...dish, share: 0.25 }], [])] }))
    api.on('GET /api/food/foods', () => ({ status: 200, body: [{ id: 'beef', name: 'Bœuf haché', referenceUnit: '100 g' }, { id: 'salad', name: 'Salade verte', referenceUnit: '100 g' }] }))
    api.on('GET /api/food/recipes', () => ({ status: 200, body: [{ id: 'r2', name: 'Dhal', ingredients: [{ foodItemId: 'salad', quantity: 200, unit: 'g' }] }] }))
    api.on('POST /api/planning/meal-prices', () => ({ status: 200, body: [cost, fruit.cost, cost, cost] }))
    api.on('PUT /api/planning/meals/m1', () => ({ status: 200, body: monday }))
    await page.setViewportSize(viewport)
    await page.clock.setFixedTime(now)
    await api.install(page)
    await signIn(page, now, 60)
    await page.goto('/#/planning')
    await page.getByRole('button', { name: /Lasagnes, Clémentine\s×\s3/ }).click()

    const line = page.getByRole('group', { name: 'Lasagnes' })
    await expect(line).toContainText('La moitié du plat · 4,20 €')
    await line.getByRole('button', { name: /^Lasagnes/ }).click()
    await expect(line).toContainText('À cuisiner, plat entier')
    await expect(line).toContainText('Aussi prévu mardi soir (un quart). Il reste un quart du plat à prévoir.')
    await line.getByRole('button', { name: 'Doubler le plat' }).click()
    await expect(line.getByLabel('Quantité, Bœuf haché 5 % de matière grasse')).toHaveValue('800')
    await line.getByRole('button', { name: 'Les trois quarts du plat' }).click()
    await expect(line).toContainText('Le plat est entièrement réparti.')
    await line.getByLabel('Ajouter un ingrédient').fill('sal')
    await page.getByRole('option', { name: 'Salade verte' }).click()
    await line.getByLabel('Quantité, Salade verte').fill('150')
    await line.getByRole('button', { name: 'Unité, Salade verte : g' }).click()
    await page.getByRole('menuitem', { name: 'pièce' }).click()
    if (process.env['SHOTS']) await page.screenshot({ path: `${process.env['SHOTS']}/dish-${viewport.width}.png` })

    // Another dish, from a recipe, then a food: both enter with their own ingredients or unit.
    await page.getByLabel('Ajouter un plat').fill('dh')
    await page.getByRole('option', { name: 'Dhal' }).click()
    await expect(page.getByLabel('Ajouter un plat')).toHaveValue('')
    await page.getByLabel('Ajouter un aliment').fill('sal')
    await page.getByRole('option', { name: 'Salade verte' }).click()
    await page.getByRole('group', { name: 'Salade verte' }).getByLabel('Quantité, Salade verte').fill('100')
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0)
    if (process.env['SHOTS']) await page.screenshot({ path: `${process.env['SHOTS']}/added-${viewport.width}.png` })

    const saved = page.waitForRequest(request => request.method() === 'PUT' && request.url().endsWith('/planning/meals/m1'))
    await page.getByRole('button', { name: 'Enregistrer' }).click()
    const sent = (await saved).postDataJSON() as { elements: Record<string, unknown>[] }
    expect(sent.elements[0]).toMatchObject({ kind: 'dish', dishId: 'd1', share: 0.75, ingredients: [
      { foodId: 'beef', quantity: 800, unit: 'g' }, { foodId: 'milk', quantity: 1000, unit: 'ml' }, { foodId: 'salad', quantity: 150, unit: 'pièce' }] })
    expect(sent.elements[2]).toMatchObject({ kind: 'dish', recipeId: 'r2', share: 1 })
    expect(sent.elements[3]).toMatchObject({ kind: 'food', foodId: 'salad', quantity: 100, unit: 'g' })
  })
}
