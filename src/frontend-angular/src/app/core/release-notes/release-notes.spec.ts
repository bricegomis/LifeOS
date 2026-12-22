import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { FIRST_SHOWN, MAX_SHOWN, readSeenRelease, RELEASES, unseenReleases, writeSeenRelease, type Release } from './release-notes.ts'

const releases: Release[] = Array.from({ length: 8 }, (_, index) => ({ id: 8 - index, date: '2026-12-01', items: ['x'] }))
const ids = (list: Release[]) => list.map(release => release.id)

describe('release notes', () => {
  it('shows the latest releases to a device that never saw any', () => {
    assert.deepEqual(ids(unseenReleases(releases, null)), [8, 7, 6].slice(0, FIRST_SHOWN))
  })

  it('shows what was delivered since the last one seen, up to a few', () => {
    assert.deepEqual(ids(unseenReleases(releases, 6)), [8, 7])
    assert.equal(unseenReleases(releases, 1).length, MAX_SHOWN)
  })

  it('shows nothing when up to date, or after going back to an older version', () => {
    assert.deepEqual(unseenReleases(releases, 8), [])
    assert.deepEqual(unseenReleases(releases, 9), [])
  })

  it('remembers the last release seen on the device', () => {
    const kept = new Map<string, string>()
    const storage = { getItem: (key: string) => kept.get(key) ?? null, setItem: (key: string, value: string) => { kept.set(key, value) } }
    assert.equal(readSeenRelease(storage), null)
    writeSeenRelease(3, storage)
    assert.equal(readSeenRelease(storage), 3)
  })

  it('keeps the written list newest first, with distinct growing ids and real days', () => {
    assert.ok(RELEASES.every((release, index) => index === 0 || release.id < RELEASES[index - 1]!.id))
    assert.ok(RELEASES.every((release, index) => index === 0 || release.date <= RELEASES[index - 1]!.date))
    for (const release of RELEASES) {
      assert.equal(new Date(release.date).toISOString().slice(0, 10), release.date)
      assert.ok(release.items.length > 0 && release.items.every(item => item.trim()))
    }
  })
})
