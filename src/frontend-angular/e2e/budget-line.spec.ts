import { expect, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const NOW = new Date('2026-12-21T09:00:00Z')

for (const stop of [
  { from: '2026-11', active: false, label: 'Arrêtée depuis novembre 2026', alert: true },
  { from: '2099-12', active: true, label: 'S’arrête en décembre 2099', alert: false },
]) {
  test(`a line is reopened from its page, stop ${stop.from}`, async ({ page }) => {
    const api = new FakeApi()
    let line = { id: 'l', name: 'Sorties', category: 'Sorties', kind: 'envelope', reduce: true, fromSupplements: false, notes: null, stoppedFrom: stop.from as string | null,
      active: stop.active, amount: { fromMonth: '2000-01', amount: 100, period: 'month', months: 1 }, planned: 100, history: [] }
    api.on('GET /api/households/usages', () => ({ status: 200, body: { disabled: [], chosen: true } }))
    api.on('GET /api/budget/lines', () => ({ status: 200, body: { month: '2026-12', supplementsMonthlyCost: 0, categories: ['Sorties'], lines: [line] } }))
    api.on('GET /api/budget/lines/l', () => ({ status: 200, body: { line, months: [{ month: '2026-12', planned: 100, real: 0 }], rules: [] } }))
    api.on('GET /api/budget/operations', () => ({ status: 200, body: { from: null, to: null, unclassifiedCount: 0, toValidateCount: 0, total: 0, accounts: [], operations: [] } }))
    api.on('POST /api/budget/lines/l/resume', () => {
      line = { ...line, stoppedFrom: null, active: true }
      return { status: 200, body: line }
    })
    await page.clock.setFixedTime(NOW)
    await api.install(page)
    await signIn(page, NOW, 60)
    const mention = page.getByText(/arrêt(ée depuis|e en) /i)

    await page.goto('/#/budget/lines')
    if (!stop.active) await page.getByText('Afficher les arrêtées').click()
    await page.getByRole('button', { name: /^Sorties/ }).click()
    await expect(mention).toContainText(stop.label.toLowerCase())
    await page.getByRole('link', { name: /Sorties.*100 €/ }).click()

    await expect(mention).toHaveText(stop.label)
    expect(await mention.evaluate(tag => tag.classList.contains('is-off'))).toBe(stop.alert)
    await page.getByRole('button', { name: 'Rouvrir la ligne' }).click()
    await expect(page.getByText('« Sorties » rouverte')).toBeVisible()
    await expect(mention).toHaveCount(0)
    await expect(page.getByRole('button', { name: 'Rouvrir la ligne' })).toHaveCount(0)
    expect(api.count('POST /api/budget/lines/l/resume')).toBe(1)

    await page.getByRole('link', { name: 'Retour aux lignes prévues' }).click()
    await page.getByRole('button', { name: /^Sorties/ }).click()
    await expect(page.getByRole('link', { name: /Sorties.*100 €/ })).toBeVisible()
    await expect(mention).toHaveCount(0)
  })
}
