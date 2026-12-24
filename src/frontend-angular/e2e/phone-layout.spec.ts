import { expect, type Page, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const NOW = new Date('2026-12-21T09:00:00Z')
test.use({ viewport: { width: 375, height: 740 }, hasTouch: true })

const videoGame = (id: string, title: string, state: string) => ({
  id, title, year: 2020, developer: null, publisher: null, platforms: ['switch'], genres: ['Aventure'], minPlayers: 1, maxPlayers: 1, modes: ['solo'], pegi: 7,
  description: null, notes: null, state, veryWanted: false, droppedReason: null, notWantedReason: null, suggestedOn: null, suggestionReason: null, hoursPlayed: null,
  progress: state === 'playing' ? 40 : null, lastPlayedOn: null, finishedOn: [], hasImage: false, mean: 8, lovedByAll: false,
  ratings: [{ memberProfileId: 'a', profileName: 'Moi', rating: 8, comment: null }],
  igdb: { id: null, rating: null, votes: null, criticRating: null, checkedAt: null, url: null }, updatedAt: '2026-12-21T10:00:00Z',
})

async function open(page: Page, path: string, prepare: (api: FakeApi) => void = () => undefined): Promise<FakeApi> {
  const api = new FakeApi()
  api.on('GET /api/households/usages', () => ({ status: 200, body: { disabled: [], chosen: true } }))
  prepare(api)
  await page.clock.setFixedTime(NOW)
  await api.install(page)
  await signIn(page, NOW, 60)
  await page.goto(`/#${path}`)
  return api
}

test('the active page chip and state tab are brought into view', async ({ page }) => {
  await open(page, '/video-games?tab=notwanted', api => api.on('GET /api/video-games/games', () => ({ status: 200, body: [videoGame('1', 'Hades', 'playing'), videoGame('2', 'Celeste', 'notwanted')] })))
  await expect(page.locator('.chips-bar .is-on')).toHaveText('Jeux vidéo')
  await expect(page.locator('.chips-bar .is-on')).toBeInViewport({ ratio: 1 })
  await expect(page.locator('app-library-tabs .is-on')).toHaveText(/Pas envie\s*1/)
  // A browser scrolls by whole pixels: the last one may be a fraction short.
  await expect(page.locator('app-library-tabs .is-on')).toBeInViewport({ ratio: 0.99 })
})

test('the filters of a library open from one button, which counts those in use', async ({ page }) => {
  await open(page, '/video-games', api => api.on('GET /api/video-games/games', () => ({ status: 200, body: [videoGame('1', 'Hades', 'playing'), videoGame('2', 'Celeste', 'notwanted')] })))
  await page.getByRole('button', { name: 'Replier l’astuce' }).click()
  await expect(page.locator('app-library-tabs .is-on')).toHaveText(/Tous\s*1/)
  await page.getByRole('button', { name: 'Filtres et tri' }).click()
  await page.getByRole('button', { name: 'Moyenne' }).click()
  await expect(page.getByRole('button', { name: 'Filtres et tri · 1' })).toBeVisible()
})

test('a page with several ways to add opens them from the +', async ({ page }) => {
  await open(page, '/budget/operations', api => api.on('GET /api/budget/lines', () => ({ status: 200, body: { lines: [] } })))
  await page.getByRole('button', { name: 'Ajouter', exact: true }).click()
  await expect(page.getByRole('menuitem', { name: 'Importer un relevé OFX' })).toBeVisible()
  await page.getByRole('menuitem', { name: 'Ajouter une opération' }).click()
  await expect(page.getByRole('dialog').getByRole('heading', { name: 'Ajouter une opération' })).toBeVisible()
})

test('the sparkle sits in the top bar and the bell shows its number', async ({ page }) => {
  await open(page, '/tasks', api => api.on('GET /api/reminders/notifications', () => ({ status: 200, body: { unread: 3, items: [], pending: [] } })))
  const sparkle = page.getByRole('button', { name: /Demander à Claude/ })
  await expect(sparkle).toBeVisible()
  expect((await sparkle.boundingBox())!.y).toBeLessThan(56)
  await sparkle.click()
  await expect(page.locator('#assistant-tip')).toBeInViewport({ ratio: 1 })
  await expect(page.getByRole('link', { name: 'Notifications, 3 à voir' }).locator('.mat-badge-content')).toHaveText('3')
  await expect(page.locator('.mat-badge-content')).toHaveCSS('font-size', /^(?!0)/)
})

test('a todo is postponed from a visible button', async ({ page }) => {
  await open(page, '/today')
  await page.getByRole('button', { name: 'Reporter « Changer le filtre »' }).click()
  await expect(page.getByRole('heading', { name: 'Reporter « Changer le filtre »' })).toBeVisible()
})

test('an operation classified by a rule is validated with a tick and stays in place', async ({ page }) => {
  const operation = (id: string, label: string, more: object) => ({ id, date: '2026-12-03', postedOn: null, label, amount: -1045.58, source: 'ofx', account: '00099',
    lineId: 'l', lineName: 'Courses', spread: 1, classifiedBy: 'rule', ruleId: 'r', validated: false, ...more })
  const api = await open(page, '/budget/operations', fake => {
    fake.on('GET /api/budget/operations', () => ({ status: 200, body: { from: null, to: null, unclassifiedCount: 1, toValidateCount: 1, total: -3136.74, accounts: [], operations: [
      operation('a', 'CARTE 03/12/26 CARREFOUR MARKET NANTES CB*1', {}),
      operation('b', 'PRLV SEPA PAYPAL', { lineId: null, lineName: null, classifiedBy: null, ruleId: null }),
      operation('c', 'CARTE 02/12/26 LE PASSIONNE CB*1', { classifiedBy: 'hand', ruleId: null, validated: true })] } }))
    fake.on('PUT /api/budget/operations/a/validation', () => ({ status: 200, body: {} }))
  })
  const tick = page.getByRole('button', { name: 'Valider « CARREFOUR MARKET NANTES »' })
  await expect(page.getByRole('button', { name: 'À valider (1)' })).toBeVisible()
  await expect(tick).toHaveAttribute('aria-pressed', 'false')
  await tick.click()
  await expect(tick).toHaveAttribute('aria-pressed', 'true')
  await expect(page.getByRole('button', { name: 'À valider (0)' })).toBeVisible()
  expect(api.count('PUT /api/budget/operations/a/validation')).toBe(1)
  await expect(page.getByRole('button', { name: /Valider « PAYPAL »/ })).toHaveCount(0)
})
