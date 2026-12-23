import assert from 'node:assert/strict'
import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join, relative } from 'node:path'
import { describe, it } from 'node:test'
import { dayTitle, parisClock, parisToday } from './paris-day.ts'

const appDir = new URL('..', import.meta.url).pathname

function files(dir: string): string[] {
  return readdirSync(dir).flatMap(name => {
    const path = join(dir, name)
    if (statSync(path).isDirectory()) return files(path)
    return name.endsWith('.ts') && !name.endsWith('.spec.ts') ? [path] : []
  })
}

describe('today in Paris', () => {
  it('turns at midnight in Paris, in winter and in summer', () => {
    assert.equal(parisToday(new Date('2026-12-21T22:59:00Z')), '2026-12-21')
    assert.equal(parisToday(new Date('2026-12-21T23:30:00Z')), '2026-12-22')
    assert.equal(parisToday(new Date('2026-07-01T22:30:00Z')), '2026-07-02')
  })

  it('writes the day and the time of the home page', () => {
    assert.equal(dayTitle('2026-12-23'), 'Mercredi 23 décembre')
    assert.equal(parisClock(new Date('2026-12-21T23:30:00Z')), '00:30')
  })

  it('is never computed in UTC (the day before, until 1 or 2 am) nor from the device time zone', () => {
    const offenders = files(appDir).filter(path => /new Date\(\)\.toISOString\(\)\.slice|getTimezoneOffset|getFullYear\(\)\}-/.test(readFileSync(path, 'utf8')))
    assert.deepEqual(offenders.map(path => relative(appDir, path)), [])
  })
})
