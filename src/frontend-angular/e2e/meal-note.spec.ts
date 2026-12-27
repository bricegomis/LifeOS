import { expect, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const MONDAY = '2026-12-21'
const now = new Date(`${MONDAY}T09:00:00+01:00`)
const note = 'Les enfants arrivent vers 19 h, sortir le plat du congélateur le matin et prévoir une version sans fromage pour Léo.\nPenser au pain.'
const meal = {
  id: 'm1', date: MONDAY, moment: 'dinner', start: '18:30:00', end: '19:30:00', durationMinutes: 60, place: 'home', profileIds: [], nothing: false, nothingNote: null, note,
  elements: [{ kind: 'text', role: null, foodId: null, label: 'Omelette', text: 'Omelette', ready: false, readyNote: null, dish: null, share: null, quantity: null,
    unit: null, estimatedCost: null, estimateNote: null, cost: null }],
  state: 'planned', proposalId: null, refuseReason: null, skipped: false, sessionOverlaps: [], workday: null, cost: null, dishUses: [],
}

test('a long meal note is read over several lines on the phone, in the day and in the window', async ({ page }) => {
  const api = new FakeApi()
  api.on('GET /api/households/usages', () => ({ status: 200, body: { disabled: [], chosen: true } }))
  api.on(`GET /api/planning/sport-weeks/${MONDAY}`, () => ({ status: 404 }))
  api.on('GET /api/households/members', () => ({ status: 200, body: { memberProfiles: [] } }))
  api.on('GET /api/planning/meals', () => ({ status: 200, body: [meal] }))
  api.on('PUT /api/planning/meals/m1', () => ({ status: 200, body: meal }))
  await page.setViewportSize({ width: 390, height: 844 })
  await page.clock.setFixedTime(now)
  await api.install(page)
  await signIn(page, now, 60)
  await page.goto('/#/planning')

  const block = page.getByRole('button', { name: /Omelette/ })
  const meta = block.locator('.meta')
  await expect(meta).toContainText('Penser au pain.')
  expect(await meta.evaluate(e => e.clientHeight)).toBeGreaterThan(40)
  // Neither the note nor the block cuts a line.
  expect(await meta.evaluate(e => e.scrollHeight - e.clientHeight)).toBeLessThanOrEqual(1)
  expect(await block.evaluate(e => e.scrollHeight - e.clientHeight)).toBeLessThanOrEqual(1)
  if (process.env['SHOTS']) { await block.scrollIntoViewIfNeeded(); await page.screenshot({ path: `${process.env['SHOTS']}/note-day.png` }) }

  await block.click()
  const field = page.getByRole('dialog').getByLabel('Note')
  await expect(field).toHaveValue(note)
  await expect.poll(() => field.evaluate(e => e.scrollHeight - e.clientHeight)).toBeLessThanOrEqual(1)
  expect(await field.evaluate(e => e.clientHeight)).toBeGreaterThan(60)
  if (process.env['SHOTS']) { await field.scrollIntoViewIfNeeded(); await page.screenshot({ path: `${process.env['SHOTS']}/note-window.png` }) }

  // An opened window takes the focus at the end of its animation: typing before would send the last keys to its close button.
  await expect(page.getByRole('button', { name: 'Fermer la fenêtre' })).toBeFocused()
  // Enter starts a new line, it does not save.
  await field.press('ControlOrMeta+End')
  await field.press('Enter')
  await field.pressSequentially('Et au dessert.')
  const saved = page.waitForRequest(request => request.method() === 'PUT' && request.url().endsWith('/planning/meals/m1'))
  await page.getByRole('button', { name: 'Enregistrer' }).click()
  expect((await saved).postDataJSON()).toMatchObject({ note: `${note}\nEt au dessert.` })
})
