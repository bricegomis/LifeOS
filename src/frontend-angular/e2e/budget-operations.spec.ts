import { expect, type Page, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const NOW = new Date('2026-12-21T09:00:00Z')

interface Operation { id: string, date: string, label: string, lineId: string | null, validated: boolean }

/** 130 operations over two years, one Netflix a month, the last of them not classified. */
function history(): Operation[] {
  const months = Array.from({ length: 24 }, (_, i) => new Date(Date.UTC(2026, 11 - i, 5)).toISOString().slice(0, 10))
  const netflix = months.map((date, i) => ({ id: `n${i}`, date, label: 'PRLV SEPA NETFLIX', lineId: i ? 'l' : null, validated: false }))
  const others = Array.from({ length: 106 }, (_, i) => ({ id: `o${i}`, date: months[i % 24]!, label: `CARTE BOULANGERIE ${i}`, lineId: 'l', validated: true }))
  return [...netflix, ...others].sort((a, b) => b.date.localeCompare(a.date))
}

async function open(page: Page, path: string): Promise<{ asked: URLSearchParams[], ticked: string[][] }> {
  const api = new FakeApi()
  const asked: URLSearchParams[] = []
  const ticked: string[][] = []
  const operations = history()
  api.on('GET /api/households/usages', () => ({ status: 200, body: { disabled: [], chosen: true } }))
  api.on('GET /api/budget/lines', () => ({ status: 200, body: { lines: [{ id: 'l', name: 'Abonnements', category: 'Loisirs', kind: 'envelope', active: true }] } }))
  api.on('GET /api/budget/operations', (_, params) => {
    asked.push(params)
    const from = params.get('from'), to = params.get('to')
    const period = operations.filter(o => (!from || o.date >= from) && (!to || o.date <= to))
    const filter = params.get('filter')
    const listed = period.filter(o => filter === 'unclassified' ? !o.lineId : filter === 'tovalidate' ? !!o.lineId && !o.validated : true)
    return { status: 200, body: { from, to, unclassifiedCount: period.filter(o => !o.lineId).length, toValidateCount: period.filter(o => o.lineId && !o.validated).length,
      total: 0, accounts: [], operations: listed.map(o => ({ ...o, postedOn: null, amount: -10, source: 'ofx', account: '00099', lineName: o.lineId ? 'Abonnements' : null,
        spread: 1, classifiedBy: o.lineId ? 'rule' : null, ruleId: null })) } }
  })
  api.on('PUT /api/budget/operations/validation', body => {
    const { ids } = body as { ids: string[] }
    ticked.push(ids)
    for (const o of operations) if (ids.includes(o.id)) o.validated = true
    return { status: 200, body: { changed: ids.length } }
  })
  for (const o of operations) api.on(`PUT /api/budget/operations/${o.id}/validation`, body => {
    o.validated = (body as { validated: boolean }).validated
    return { status: 200, body: o }
  })
  api.on('PUT /api/budget/operations/classification', body => {
    const { ids, lineId, ruleText } = body as { ids: string[], lineId: string, ruleText: string | null }
    ticked.push(ids)
    for (const o of operations) if (ids.includes(o.id)) { o.lineId = lineId; o.validated = true }
    return { status: 200, body: { changed: ids.length, rule: ruleText ? {} : null, classified: 0 } }
  })
  await page.clock.setFixedTime(NOW)
  await api.install(page)
  await signIn(page, NOW, 60)
  await page.goto(`/#${path}`)
  return { asked, ticked }
}

test('a search goes through every date and its results are validated at once', async ({ page }) => {
  const { asked, ticked } = await open(page, '/budget/operations')
  await expect(page.getByRole('heading', { name: '130 opérations' })).toBeVisible()
  expect([asked[0]!.get('from'), asked[0]!.get('to'), asked[0]!.get('month')]).toEqual([null, null, null])
  // Only the first rows are drawn.
  await expect(page.locator('.lo-row')).toHaveCount(60)
  await expect(async () => {
    await page.locator('.lo-row').last().scrollIntoViewIfNeeded()
    await expect(page.locator('.lo-row')).toHaveCount(130, { timeout: 200 })
  }).toPass()

  await page.getByRole('searchbox', { name: 'Rechercher dans les libellés' }).fill('netflix')
  await expect(page.getByRole('heading', { name: '24 opérations' })).toBeVisible()
  await expect(page.getByText('5 janv. 2025', { exact: false })).toBeVisible()
  await page.getByRole('button', { name: 'Tout valider (23)' }).click()
  await page.getByRole('alertdialog').getByRole('button', { name: 'Tout valider' }).click()
  await expect(page.getByText('23 opérations validées')).toBeVisible()
  await expect(page.getByRole('button', { name: 'À valider (0)' })).toBeVisible()
  await expect(page.getByRole('button', { name: /^Tout valider/ })).toHaveCount(0)
  await expect(page.locator('.check.is-on')).toHaveCount(23)
  expect(ticked).toHaveLength(1)
  // The one without a line is not sent.
  expect(ticked[0]).not.toContain('n0')
})

test('a ticked operation leaves « À valider », and the search is emptied with its cross', async ({ page }) => {
  await open(page, '/budget/operations?filter=tovalidate')
  const search = page.getByRole('searchbox', { name: 'Rechercher dans les libellés' })
  await search.fill('netflix')
  await expect(page.getByRole('heading', { name: '23 opérations' })).toBeVisible()
  await page.locator('.check').first().click()
  await expect(page.getByRole('heading', { name: '22 opérations' })).toBeVisible()
  await page.getByRole('button', { name: 'Annuler' }).click()
  await expect(page.getByRole('heading', { name: '23 opérations' })).toBeVisible()

  await page.getByRole('button', { name: 'Tout valider (23)' }).click()
  await page.getByRole('alertdialog').getByRole('button', { name: 'Tout valider' }).click()
  await expect(page.getByText('Plus rien à valider avec « netflix ».')).toBeVisible()
  await expect(page.locator('.lo-row')).toHaveCount(0)

  await page.getByRole('button', { name: 'Effacer la recherche' }).click()
  await expect(search).toHaveValue('')
  await expect(search).toBeFocused()
  await expect(page.getByRole('button', { name: 'Effacer la recherche' })).toHaveCount(0)
})

test('the chip holds through a search, « Tout valider » and an emptied search', async ({ page }) => {
  const { asked } = await open(page, '/budget/operations')
  await expect(page.getByRole('heading', { name: '130 opérations' })).toBeVisible()
  const search = page.getByRole('searchbox', { name: 'Rechercher dans les libellés' })
  // The search first, then the chip.
  await search.fill('netflix')
  await page.getByRole('button', { name: 'À valider (23)' }).click()
  await expect(page.getByRole('heading', { name: '23 opérations' })).toBeVisible()
  await page.getByRole('button', { name: 'Tout valider (23)' }).click()
  await page.getByRole('alertdialog').getByRole('button', { name: 'Tout valider' }).click()
  await expect(page.getByText('Plus rien à valider avec « netflix ».')).toBeVisible()
  await search.fill('')
  await expect(page.getByText('Tout ce qui est rangé est validé.')).toBeVisible()
  await expect(page.locator('.lo-row')).toHaveCount(0)
  expect(asked.at(-1)!.get('filter')).toBe('tovalidate')

  // Back to every operation, the ticked ones included, then to the chip.
  await page.getByRole('button', { name: 'Toutes', exact: true }).click()
  await expect(page.getByRole('heading', { name: '130 opérations' })).toBeVisible()
  await page.getByRole('button', { name: 'Non classées (1)' }).click()
  await expect(page.getByRole('heading', { name: '1 opération' })).toBeVisible()
  await page.getByRole('button', { name: 'À valider (0)' }).click()
  await expect(page.locator('.lo-row')).toHaveCount(0)
})

test('the operations a search gathers go to one line at once', async ({ page }) => {
  const { ticked } = await open(page, '/budget/operations')
  await expect(page.getByRole('heading', { name: '130 opérations' })).toBeVisible()
  // Not on the whole list.
  await expect(page.getByRole('button', { name: /^Tout ranger/ })).toHaveCount(0)
  await page.getByRole('searchbox', { name: 'Rechercher dans les libellés' }).fill('netflix')
  await page.getByRole('button', { name: 'Tout ranger (24)' }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog.getByLabel('Libellé contient')).toHaveValue('NETFLIX')
  await dialog.getByRole('combobox', { name: 'Ligne' }).click()
  await page.getByRole('option', { name: 'Abonnements' }).click()
  await dialog.getByRole('button', { name: 'Ranger', exact: true }).click()
  await expect(page.getByText('24 opérations rangées dans « Abonnements » · règle créée')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Non classées (0)' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'À valider (0)' })).toBeVisible()
  expect(ticked[0]).toHaveLength(24)
})

test('the period is a filter: presets, then dates', async ({ page }) => {
  const { asked } = await open(page, '/budget/operations')
  await page.getByRole('button', { name: 'Période : Toutes les dates' }).click()
  await page.getByRole('menuitemradio', { name: '3 derniers mois' }).click()
  await expect(page.getByRole('heading', { name: /du 1 oct\. au 31 déc\./ })).toBeVisible()
  expect([asked.at(-1)!.get('from'), asked.at(-1)!.get('to')]).toEqual(['2026-10-01', '2026-12-31'])

  // The dates start from the period on screen.
  await page.getByRole('button', { name: 'Période : 3 derniers mois' }).click()
  await page.getByRole('menuitemradio', { name: 'Du… au…' }).click()
  await expect(page.getByLabel('Du', { exact: true })).toHaveValue('2026-10-01')
  await page.getByLabel('Au', { exact: true }).fill('2026-10-31')
  await expect(page.getByRole('heading', { name: /du 1 oct\. au 31 oct\./ })).toBeVisible()
  const reads = asked.length
  await page.getByLabel('Au', { exact: true }).fill('2026-09-30')
  await expect(page.getByText('La date de début est après la date de fin.')).toBeVisible()
  expect(asked).toHaveLength(reads)
  await page.getByLabel('Du', { exact: true }).fill('')
  await expect(page.getByRole('heading', { name: /jusqu’au 30 sept\./ })).toBeVisible()
})

test('the month page opens what is left to classify in its month', async ({ page }) => {
  const { asked } = await open(page, '/budget/operations?filter=unclassified&month=2026-11')
  await expect(page.getByText('Tout est rangé sur cette période.')).toBeVisible()
  expect(asked.map(p => [p.get('from'), p.get('to'), p.get('filter')])).toEqual([['2026-11-01', '2026-11-30', 'unclassified']])
})
