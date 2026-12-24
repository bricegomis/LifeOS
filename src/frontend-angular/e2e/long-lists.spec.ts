import { expect, test, type Page } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const NOW = new Date('2026-12-21T09:00:00Z')
/** A picture of one pixel. */
const PIXEL = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==', 'base64')

const film = (n: number) => ({
  id: `f${n}`, kind: 'film', title: `Film ${String(n).padStart(3, '0')}`, year: 2020, durationMinutes: 100, production: null, genres: [n % 2 ? 'Drame' : 'SF'],
  notes: null, summary: null, summaryFromTmdb: false, state: 'towatch', notWantedReason: null, suggestedOn: null, suggestionReason: null, suggestedFor: [],
  lastRating: null, watchCount: 0, episodesTotal: 0, episodesSeen: 0, nextEpisode: null, startedOn: null, lastFinishedOn: null, hasImage: true,
  publicRatings: {}, seasons: [], viewings: [], profiles: [{ memberProfileId: 'p1', name: 'Test', state: 'towatch', seen: false }], updatedAt: '2026-12-01',
})

async function openLibrary(page: Page): Promise<FakeApi> {
  const api = new FakeApi()
  const titles = Array.from({ length: 300 }, (_, n) => film(n))
  api.on('GET /api/screen/titles', () => ({ status: 200, body: titles }))
  for (const { id } of titles) api.on(`GET /api/screen/titles/${id}/image`, () => ({ status: 200, file: { type: 'image/png', bytes: PIXEL } }))
  await page.clock.setFixedTime(NOW)
  await api.install(page)
  await signIn(page, NOW, 60)
  await page.goto('/#/screen')
  await expect(page.locator('.tile').first()).toBeVisible()
  return api
}

const posters = (api: FakeApi) => api.calls.filter(call => call.endsWith('/image')).length

for (const [device, viewport] of [['computer', { width: 1280, height: 800 }], ['phone', { width: 390, height: 844 }]] as const) {
  test(`a long library draws and loads its pictures as the scroll goes (${device})`, async ({ page }) => {
    await page.setViewportSize(viewport)
    const api = await openLibrary(page)

    // The first page only, with the pictures near the screen, while the counts are those of the whole library.
    await expect(page.getByRole('button', { name: 'Afficher plus (240 restants)' })).toBeAttached()
    await expect(page.locator('.tile')).toHaveCount(60)
    await expect(page.getByRole('button', { name: /^Tous/ })).toContainText('300')
    await expect(page.locator('.tile img').first()).toBeVisible()
    expect(posters(api)).toBeLessThan(60)

    // The end comes near: the next items arrive by themselves, one page at a time.
    await page.getByRole('button', { name: /Afficher plus/ }).scrollIntoViewIfNeeded()
    await expect(page.locator('.tile')).toHaveCount(120)

    // Down to the last one.
    await expect(async () => {
      await page.locator('.tile').last().scrollIntoViewIfNeeded()
      await expect(page.locator('.tile')).toHaveCount(300, { timeout: 200 })
    }).toPass()
    await expect(page.getByRole('button', { name: /Afficher plus/ })).toHaveCount(0)
    await expect(page.getByRole('link', { name: /^Film 299/ })).toBeVisible()
  })
}

test('a search looks in the whole library and starts the list again', async ({ page }) => {
  await openLibrary(page)
  await page.getByRole('button', { name: /Afficher plus/ }).scrollIntoViewIfNeeded()
  await expect(page.locator('.tile')).toHaveCount(120)

  await page.getByRole('searchbox').fill('film 287')
  await expect(page.locator('.tile')).toHaveCount(1)
  await page.getByRole('searchbox').fill('')
  await expect(page.locator('.tile')).toHaveCount(60)
})
