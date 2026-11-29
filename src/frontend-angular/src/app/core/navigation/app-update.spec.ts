import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { QUIET_AFTER_RESUME_MS, reloadsWithoutAsking } from './app-update.ts'

describe('new version of the web app', () => {
  const resumedAt = Date.UTC(2026, 10, 29, 8, 0)

  it('replaces the old one at once just after the app is opened or brought back', () => {
    assert.equal(reloadsWithoutAsking(resumedAt + 2_000, resumedAt, false), true)
    assert.equal(reloadsWithoutAsking(resumedAt + QUIET_AFTER_RESUME_MS, resumedAt, false), true)
  })

  it('asks first once the app is in use or a window is open', () => {
    assert.equal(reloadsWithoutAsking(resumedAt + QUIET_AFTER_RESUME_MS + 1, resumedAt, false), false)
    assert.equal(reloadsWithoutAsking(resumedAt + 2_000, resumedAt, true), false)
    assert.equal(reloadsWithoutAsking(resumedAt - 1, resumedAt, false), false)
  })
})
