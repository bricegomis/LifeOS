import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import type { OutlookConnectionDto } from './outlook-sync-rules.ts'
import type { ReminderSettings } from './reminder-rules.ts'
import { groupOfFragment, remindersLine, settingsGroupOf, settingsLines, type SettingsFacts } from './settings-groups.ts'

const now = new Date('2026-12-15T13:40:00Z')

function reminders(patch: Partial<ReminderSettings> = {}): ReminderSettings {
  return {
    available: true, publicKey: null, morningAt: '07:30:00', noonAt: '12:30:00', eveningAt: '20:00:00', supplements: true,
    sportRoutines: true, tasks: true, eveningRecap: true, timedTasks: true, streakAt: '20:00:00', routineNudgesAt: ['12:00:00'], goals: true, pendingProposals: true,
    pendingGarmin: true, pendingBank: true, claudeMessages: true, devices: 1, ...patch,
  }
}

function outlook(patch: Partial<OutlookConnectionDto> = {}): OutlookConnectionDto {
  return {
    status: 'on', account: 'moi@outlook.com', calendarName: 'LifeOS', lastCheckedAt: null, lastSentAt: null, needsReconnect: false,
    failingSince: null, lastError: null, pendingChanges: 0, userCode: null, verificationUri: null, codeExpiresAt: null, pollSeconds: 0, ...patch,
  }
}

function facts(patch: Partial<SettingsFacts> = {}): SettingsFacts {
  return {
    profiles: [{ displayName: 'Moi' }, { displayName: 'Mia' }], reminders: reminders(), outlook: outlook(), feedActive: false,
    assistants: [{ clientName: 'Claude' }], tipsEnabled: true, disabledUsages: [], email: 'moi@exemple.fr', ...patch,
  }
}

describe('Settings groups', () => {
  it('finds the group of an address, not of the summary', () => {
    assert.equal(settingsGroupOf('/settings/calendar')?.title, 'Calendrier')
    assert.equal(settingsGroupOf('/settings/notifications?x=1')?.path, 'notifications')
    assert.equal(settingsGroupOf('/settings'), null)
    assert.equal(settingsGroupOf('/settings/unknown'), null)
  })

  it('sends the anchors of the former single page to their group', () => {
    assert.equal(groupOfFragment('notifications'), 'notifications')
    assert.equal(groupOfFragment('outlook'), 'calendar')
    assert.equal(groupOfFragment('calendar'), 'calendar')
    assert.equal(groupOfFragment(null), null)
  })

  it('names the summaries\' times without leading zero, only those set', () => {
    assert.equal(remindersLine(reminders()), 'Matin 7:30 · Midi 12:30 · Soir 20:00')
    assert.equal(remindersLine(reminders({ noonAt: null })), 'Matin 7:30 · Soir 20:00')
    assert.equal(remindersLine(reminders({ morningAt: null, noonAt: null, eveningAt: null })), 'Aucun résumé')
  })

  it('sums up each group in one line', () => {
    const lines = settingsLines(facts(), now)
    assert.equal(lines.household.sub, '2 profils · Moi, Mia')
    assert.equal(lines.calendar.sub, 'Outlook à jour · .ics inactive')
    assert.equal(lines.calendar.alert, false)
    assert.equal(lines.usages.sub, '11 activés sur 11')
    assert.equal(lines.assistant.sub, 'Claude connecté · astuces activées')
    assert.equal(lines.account.sub, 'moi@exemple.fr · versions')
  })

  it('turns the calendar line red when Outlook needs the user', () => {
    const reconnect = settingsLines(facts({ outlook: outlook({ needsReconnect: true }), feedActive: true }), now).calendar
    assert.deepEqual(reconnect, { sub: 'Outlook à reconnecter · .ics active', alert: true })
    const failing = settingsLines(facts({ outlook: outlook({ failingSince: '2026-12-15T12:00:00Z' }) }), now).calendar
    assert.equal(failing.alert, true)
    assert.equal(settingsLines(facts({ outlook: outlook({ status: 'off' }) }), now).calendar.sub, 'Outlook non connecté · .ics inactive')
    assert.equal(settingsLines(facts({ outlook: outlook({ status: 'unconfigured' }) }), now).calendar.sub, '.ics inactive')
  })

  it('stays quiet on what is not loaded yet', () => {
    const lines = settingsLines(facts({ profiles: null, reminders: null, outlook: null, feedActive: null, assistants: null, email: null }), now)
    assert.equal(lines.household.sub, '')
    assert.equal(lines.notifications.sub, '')
    assert.equal(lines.calendar.sub, '')
    assert.equal(lines.assistant.sub, 'astuces activées')
    assert.equal(lines.account.sub, 'versions')
  })

  it('counts several assistants and an empty household', () => {
    const lines = settingsLines(facts({ profiles: [], assistants: [{ clientName: 'Claude' }, { clientName: 'Claude Code' }], tipsEnabled: false }), now)
    assert.equal(lines.household.sub, 'Aucun profil')
    assert.equal(lines.assistant.sub, '2 assistants connectés · astuces coupées')
  })
})
