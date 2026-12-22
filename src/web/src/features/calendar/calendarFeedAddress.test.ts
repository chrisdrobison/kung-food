import { describe, expect, it } from 'vitest'
import { buildFeedAddress, buildSubscribeAddress } from './calendarFeedAddress'

describe('the calendar feed address', () => {
  it('is the path on the origin the page came from', () => {
    expect(buildFeedAddress('/api/calendar/abc.ics', 'https://kitchen.test')).toBe('https://kitchen.test/api/calendar/abc.ics')
    expect(buildFeedAddress('/api/calendar/abc.ics', 'http://localhost:5173')).toBe('http://localhost:5173/api/calendar/abc.ics')
  })

  it('is opened by calendar apps with webcal, whether the server is on https or http', () => {
    expect(buildSubscribeAddress('https://kitchen.test/api/calendar/abc.ics')).toBe('webcal://kitchen.test/api/calendar/abc.ics')
    expect(buildSubscribeAddress('http://localhost:5173/api/calendar/abc.ics')).toBe('webcal://localhost:5173/api/calendar/abc.ics')
  })
})
