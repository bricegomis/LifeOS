import { expect, type Locator, type Page, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const MONDAY = '2026-12-21'
const now = new Date(`${MONDAY}T09:00:00+01:00`)
const note = 'Rester en aisance respiratoire, passer par le bord de l’Erdre et garder deux minutes de marche si le mollet tire.\nPrendre la frontale.'
const planned = {
  id: 's1', date: MONDAY, start: '18:00:00', end: '19:00:00', durationMinutes: 60, sport: 'running', sportLabel: 'Course à pied', templateId: null, templateName: null,
  routineId: null, routineName: null, distanceKm: 8, note, remindMinutesBefore: null, state: 'planned', doneBy: null, doneSession: null, notDoneReason: null,
  proposalId: null, refuseReason: null, mealOverlaps: [], workday: null,
}
const done = {
  id: 'd1', memberProfileId: 'a', date: MONDAY, startedAt: `${MONDAY}T07:00:00Z`, endedAt: `${MONDAY}T07:50:00Z`, sport: 'running', sportLabel: 'Course à pied',
  templateId: null, templateName: null, durationMinutes: 50, distanceKm: 8, calories: null, effort: null, feel: null, feelLabel: null, averageHeartRate: null,
  maxHeartRate: null, notes: `${note}\n${note}`, source: 'manual', elevationGainMeters: null, averageSpeedKmh: null, aerobicTrainingEffect: null,
  anaerobicTrainingEffect: null, heartRateZoneSeconds: null, garminActivityId: null, garminType: null, garminName: null, sportOverridden: false, photoCount: 0,
  loadCount: 0, photos: [], loads: [], wod: null,
  aftermath: { days: 2, zones: ['calves'], zoneLabels: ['Mollets'], maxIntensity: 5, preventedTraining: false, note },
}

test.use({ viewport: { width: 390, height: 844 }, hasTouch: true })

async function open(page: Page, path: string): Promise<void> {
  const api = new FakeApi()
  api.on('GET /api/households/usages', () => ({ status: 200, body: { disabled: [], chosen: true } }))
  api.on(`GET /api/planning/sport-weeks/${MONDAY}`, () => ({ status: 404 }))
  api.on('GET /api/households/members', () => ({ status: 200, body: { memberProfiles: [] } }))
  api.on('GET /api/sport/catalog', () => ({ status: 200, body: { sports: [{ code: 'running', label: 'Course à pied', hasDistance: true }], today: MONDAY } }))
  api.on('GET /api/planning/sessions', () => ({ status: 200, body: [planned] }))
  api.on('PUT /api/planning/sessions/s1', () => ({ status: 200, body: planned }))
  api.on('GET /api/sport/sessions/d1', () => ({ status: 200, body: done }))
  await page.clock.setFixedTime(now)
  await api.install(page)
  await signIn(page, now, 60)
  await page.goto(`/#${path}`)
}

/** Every line of the text shows, nothing to scroll. */
async function expectWhole(target: Locator, height: number): Promise<void> {
  await expect.poll(() => target.evaluate(e => e.scrollHeight - e.clientHeight)).toBeLessThanOrEqual(1)
  expect(await target.evaluate(e => e.clientHeight)).toBeGreaterThan(height)
}

async function shot(page: Page, target: Locator, name: string): Promise<void> {
  if (!process.env['SHOTS']) return
  await target.scrollIntoViewIfNeeded()
  await page.screenshot({ path: `${process.env['SHOTS']}/${name}.png` })
}

test('the long note of a planned session is read in the day and in its window', async ({ page }) => {
  await open(page, '/planning')
  const block = page.locator('.block.session')
  await expect(block.locator('.meta')).toContainText('Prendre la frontale.')
  await expectWhole(block.locator('.meta'), 40)
  await expectWhole(block, 100)
  await shot(page, block, 'session-day')

  await block.click()
  const field = page.getByRole('dialog').getByLabel('Note')
  await expect(field).toHaveValue(note)
  await expectWhole(field, 60)
  await shot(page, field, 'session-window')
  // An opened window takes the focus at the end of its animation: typing before would send the last keys to its close button.
  await expect(page.getByRole('button', { name: 'Fermer la fenêtre' })).toBeFocused()
  await field.press('ControlOrMeta+End')
  await field.press('Enter')
  await field.pressSequentially('Et de l’eau.')
  const saved = page.waitForRequest(request => request.method() === 'PUT' && request.url().endsWith('/planning/sessions/s1'))
  await page.getByRole('button', { name: 'Enregistrer' }).click()
  expect((await saved).postDataJSON()).toMatchObject({ note: `${note}\nEt de l’eau.` })
})

test('the long notes of a done session are read on its page and in its follow-up window', async ({ page }) => {
  await open(page, '/sports/session/d1')
  const notes = page.getByLabel('Comment s’est passée la séance')
  await expect(notes).toHaveValue(done.notes)
  await expectWhole(notes, 120)
  await shot(page, notes, 'done-page')

  await page.getByRole('region', { name: 'Suites de la séance' }).getByRole('button', { name: 'Modifier' }).click()
  const field = page.getByRole('dialog').getByLabel('Note')
  await expect(field).toHaveValue(note)
  await expectWhole(field, 60)
})
