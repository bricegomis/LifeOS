import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { isStaleBuildError, mayReloadForStaleBuild, STALE_RELOAD_GAP_MS } from './stale-build.ts'

describe('page of a previous build', () => {
  it('recognises a page file the server no longer has, in every browser', () => {
    for (const message of [
      'Failed to fetch dynamically imported module: https://lifeos.example/chunk-DsiK-U7K.js',
      'Importing a module script failed.',
      'error loading dynamically imported module: https://lifeos.example/chunk-DsiK-U7K.js',
    ]) assert.equal(isStaleBuildError(new TypeError(message)), true)
  })

  it('leaves other navigation errors alone', () => {
    for (const error of [new Error('Http failure response: 500'), new RangeError('Invalid time value'), null, undefined, 42]) {
      assert.equal(isStaleBuildError(error), false)
    }
  })

  it('reloads at most once a minute', () => {
    const now = Date.UTC(2026, 10, 29, 8, 0)
    assert.equal(mayReloadForStaleBuild(null, now), true)
    assert.equal(mayReloadForStaleBuild('nope', now), true)
    assert.equal(mayReloadForStaleBuild(String(now - 1_000), now), false)
    assert.equal(mayReloadForStaleBuild(String(now - STALE_RELOAD_GAP_MS), now), true)
    assert.equal(mayReloadForStaleBuild(String(now + 60_000), now), true)
  })
})
