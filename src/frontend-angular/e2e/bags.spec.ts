import { expect, test, type Page } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const NOW = new Date('2027-01-01T08:00:00+01:00')
interface Item { id: string, label: string, optional: boolean, packed: boolean }
interface Bag { id: string, name: string, icon: string, color: string, items: Item[], cardState: string, printedAt: string | null, archived: boolean, cards: number }
interface Written { name: string, icon: string, color: string, items: { id: string | null, label: string, optional: boolean }[] }

/** « Prêt à partir » (ADR 0051): two bags kept in memory. */
async function open(page: Page, path: string): Promise<{ api: FakeApi, bags: Bag[], printed: unknown[] }> {
  const api = new FakeApi()
  const item = (label: string, optional = false): Item => ({ id: label, label, optional, packed: false })
  const bags: Bag[] = [
    { id: 'pool', name: 'Sac de piscine', icon: 'pool', color: 'blue', items: [item('Maillot de bain'), item('Bonnet')], cardState: 'current', printedAt: NOW.toISOString(), archived: false, cards: 1 },
    { id: 'work', name: 'Sac de travail', icon: 'work', color: 'green', items: [item('Ordinateur'), item('Repas du midi'), item('T-shirt de sport', true)], cardState: 'stale', printedAt: NOW.toISOString(), archived: false, cards: 1 },
  ]
  const printed: unknown[] = []
  api.on('GET /api/tasks/bags', (_, query) => ({ status: 200, body: bags.filter(bag => String(bag.archived) === (query.get('archived') ?? 'false')) }))
  for (const bag of bags) {
    const url = `/api/tasks/bags/${bag.id}`
    api.on(`GET ${url}`, () => ({ status: 200, body: bag }))
    api.on(`PUT ${url}`, body => {
      const written = body as Written
      Object.assign(bag, written, { cardState: 'stale', items: written.items.map(line => ({ ...line, id: line.id ?? line.label, packed: bag.items.find(old => old.id === line.id)?.packed ?? false })) })
      return { status: 200, body: bag }
    })
    api.on(`POST ${url}/reset`, () => { for (const line of bag.items) line.packed = false; return { status: 200, body: bag } })
    api.on(`POST ${url}/archive`, () => { bag.archived = true; return { status: 200, body: bag } })
    for (const line of bag.items)
      api.on(`PUT ${url}/items/${encodeURIComponent(line.id)}/packed`, body => { line.packed = (body as { packed: boolean }).packed; return { status: 200, body: bag } })
  }
  api.on('POST /api/tasks/bag-cards', body => {
    printed.push(body)
    for (const bag of bags) if ((body as { bagIds: string[] }).bagIds.includes(bag.id)) bag.cardState = 'current'
    return { status: 200, file: { type: 'application/pdf', bytes: Buffer.from('%PDF-1.4\n%%EOF') } }
  })
  await page.clock.setFixedTime(NOW)
  await api.install(page)
  await signIn(page, NOW, 60)
  await page.goto(`/#${path}`)
  return { api, bags, printed }
}

for (const size of [{ width: 390, height: 844 }, { width: 1280, height: 800 }]) {
  test.describe(`${size.width} px`, () => {
    test.use({ viewport: size })

    test('a bag is packed with one touch per item, then reset', async ({ page }) => {
      const { bags } = await open(page, '/tasks/bags')
      await page.getByRole('link', { name: /Sac de travail/ }).click()
      await page.getByRole('checkbox', { name: 'Ordinateur' }).click()
      await expect(page.getByText('1 sur 2 dans le sac')).toBeVisible()
      await page.getByRole('checkbox', { name: 'T-shirt de sport' }).click()
      await expect(page.getByText('1 sur 2 dans le sac')).toBeVisible()
      await expect.poll(() => bags[1]!.items.map(item => item.packed)).toEqual([true, false, true])
      await page.getByRole('button', { name: 'Réinitialiser' }).click()
      await expect(page.getByText('0 sur 2 dans le sac')).toBeVisible()
      expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
    })

    test('the list is edited in one window and Enter writes the next item', async ({ page }) => {
      const { bags } = await open(page, '/tasks/bag/pool')
      await page.getByRole('button', { name: /^Modifier/ }).filter({ visible: true }).click()
      const dialog = page.getByRole('dialog')
      await dialog.getByRole('button', { name: 'Descendre Maillot de bain' }).click()
      await dialog.getByRole('button', { name: 'Ajouter un élément' }).click()
      await page.keyboard.type('Lunettes')
      await page.keyboard.press('Enter')
      await page.keyboard.type('Serviette')
      await dialog.getByRole('button', { name: 'Ajouter une option' }).click()
      await page.keyboard.type('Palmes')
      await dialog.getByRole('radio', { name: 'Turquoise' }).click()
      await dialog.getByRole('button', { name: 'Enregistrer' }).click()
      await expect(page.getByText('À réimprimer')).toBeVisible()
      expect(bags[0]!.items.map(item => item.label)).toEqual(['Bonnet', 'Maillot de bain', 'Lunettes', 'Serviette', 'Palmes'])
      expect([bags[0]!.color, bags[0]!.items[4]!.optional]).toEqual(['teal', true])
    })

    test('the cards to print are chosen at first, with blank ones on demand, and open as a PDF', async ({ page, context }) => {
      const { printed } = await open(page, '/tasks/bags')
      await page.getByRole('button', { name: 'Générer les fiches' }).click()
      const dialog = page.getByRole('dialog')
      await expect(dialog.getByText('1 fiche sur 1 feuille A4')).toBeVisible()
      await dialog.getByRole('checkbox', { name: 'Sac de piscine' }).click()
      await dialog.getByRole('button', { name: 'Une fiche vierge de plus' }).click()
      await expect(dialog.getByText('3 fiches sur 1 feuille A4')).toBeVisible()
      const tab = context.waitForEvent('page')
      await dialog.getByRole('button', { name: 'Générer', exact: true }).click()
      await tab
      await expect(dialog).toBeHidden()
      expect(printed).toEqual([{ bagIds: ['pool', 'work'], blankCards: 1 }])
      await expect(page.getByText('Fiche à jour')).toHaveCount(2)
    })
  })
}

test('an archived bag leaves the list and is found again with the filter', async ({ page }) => {
  await open(page, '/tasks/bag/work')
  await page.getByRole('button', { name: 'Plus d’actions' }).click()
  await page.getByRole('menuitem', { name: 'Archiver' }).click()
  await expect(page.getByRole('link', { name: /Sac de piscine/ })).toBeVisible()
  await expect(page.getByRole('link', { name: /Sac de travail/ })).toHaveCount(0)
  await page.getByRole('button', { name: 'Afficher les sacs archivés' }).click()
  await expect(page.getByRole('link', { name: /Sac de travail/ })).toBeVisible()
})
