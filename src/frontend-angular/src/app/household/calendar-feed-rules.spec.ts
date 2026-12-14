import assert from 'node:assert/strict'
import { describe, it } from 'node:test'
import { calendarFeedUrl } from './calendar-feed-rules.ts'

describe('calendar feed address', () => {
  it('joins the API base, the feed route and the token, with .ics for the calendars', () => {
    assert.equal(calendarFeedUrl('https://api.example/', 'abc_-9'), 'https://api.example/api/planning/calendar-feeds/abc_-9.ics')
    assert.equal(calendarFeedUrl('https://api.example', 'x'), 'https://api.example/api/planning/calendar-feeds/x.ics')
  })
})
