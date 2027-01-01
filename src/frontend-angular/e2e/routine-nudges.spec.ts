import { expect, test } from '@playwright/test'
import { FakeApi, signIn } from './fake-api'

const NOW = new Date('2026-12-21T09:00:00Z')

test('the times of « Routines à avancer » are changed, added and removed in the settings', async ({ page }) => {
  const api = new FakeApi()
  let settings: Record<string, unknown> = {
    available: false, publicKey: null, morningAt: '07:30:00', noonAt: null, eveningAt: '21:00:00', supplements: true, sportRoutines: true,
    tasks: true, eveningRecap: true, timedTasks: true, streakAt: '20:00:00', goals: true, pendingProposals: true, pendingGarmin: true,
    pendingBank: true, claudeMessages: true, devices: 0, routineNudgesAt: ['12:00:00', '15:00:00', '18:00:00'],
  }
  api.on('GET /api/reminders/settings', () => ({ status: 200, body: settings }))
  api.on('PUT /api/reminders/settings', body => { settings = { ...settings, ...body as object }; return { status: 200, body: settings } })
  await page.setViewportSize({ width: 390, height: 844 })
  await page.clock.setFixedTime(NOW)
  await api.install(page)
  await signIn(page, NOW, 60)
  await page.goto('/#/settings/notifications')

  const nudges = page.getByRole('group', { name: /Routines à avancer/ })
  await expect(nudges.getByLabel('Heure')).toHaveCount(3)
  await nudges.getByRole('button', { name: 'Retirer le rappel de 15:00' }).click()
  await nudges.getByLabel('Heure').first().fill('10:30')
  await nudges.getByRole('button', { name: 'Ajouter une heure' }).click()
  await expect(nudges.getByLabel('Heure').last()).toHaveValue('19:00')
  await page.getByRole('button', { name: 'Enregistrer' }).click()
  await expect.poll(() => settings['routineNudgesAt']).toEqual(['10:30:00', '18:00:00', '19:00:00'])
  await expect(nudges.getByLabel('Heure')).toHaveCount(3)
})
