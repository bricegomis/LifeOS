import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { outlookStateLine, outlookView, pollDelayMs, type OutlookConnectionDto } from './outlook-sync-rules.ts'

const now = new Date('2026-12-15T13:40:00Z')

function connection(patch: Partial<OutlookConnectionDto> = {}): OutlookConnectionDto {
  return {
    status: 'on', account: 'moi@outlook.com', calendarName: 'LifeOS', lastCheckedAt: '2026-12-15T13:39:00Z',
    lastSentAt: '2026-12-15T13:32:00Z', needsReconnect: false, failingSince: null, lastError: null, pendingChanges: 0,
    userCode: null, verificationUri: null, codeExpiresAt: null, pollSeconds: 0, ...patch,
  }
}

describe('Outlook sync section', () => {
  it('shows the sign-in steps, a working sync, or what blocks it', () => {
    assert.equal(outlookView(null), 'off')
    assert.equal(outlookView(connection({ status: 'unconfigured' })), 'unconfigured')
    assert.equal(outlookView(connection({ status: 'code' })), 'code')
    assert.equal(outlookView(connection(), now), 'ok')
    assert.equal(outlookView(connection({ needsReconnect: true, failingSince: '2026-12-15T13:39:00Z' }), now), 'reconnect')
    // A failure under an hour is retried quietly; past an hour, the section says so.
    assert.equal(outlookView(connection({ failingSince: '2026-12-15T13:00:00Z' }), now), 'ok')
    assert.equal(outlookView(connection({ failingSince: '2026-12-15T12:30:00Z' }), now), 'failing')
  })

  it('says when the last change went, in Paris, and what waits', () => {
    assert.equal(outlookStateLine(connection(), now), 'À jour · dernier envoi à 14:32')
    assert.equal(outlookStateLine(connection({ lastSentAt: '2026-12-12T13:32:00Z' }), now), 'À jour · dernier envoi le 12 déc. à 14:32')
    assert.equal(outlookStateLine(connection({ lastSentAt: null }), now), 'À jour')
    assert.equal(outlookStateLine(connection({ pendingChanges: 1 }), now), '1 changement en attente : envoi dans la minute')
    assert.equal(outlookStateLine(connection({ calendarName: null, pendingChanges: 3 }), now), 'Création du calendrier dans la minute…')
    assert.equal(outlookStateLine(connection({ needsReconnect: true, pendingChanges: 2, lastSentAt: '2026-12-15T13:05:00Z' }), now),
      'Dernier envoi réussi à 14:05 ; 2 changements en attente')
  })

  it('asks Microsoft at its pace, never faster than every 3 seconds', () => {
    assert.equal(pollDelayMs(connection({ pollSeconds: 5 })), 5000)
    assert.equal(pollDelayMs(connection({ pollSeconds: 1 })), 3000)
    assert.equal(pollDelayMs(connection({ pollSeconds: 0 })), 5000)
  })
})
