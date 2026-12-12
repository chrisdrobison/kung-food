import { describe, expect, it } from 'vitest'
import { feedAddress, sinceWords, subscribeAddress } from './calendarFeedAddress'

describe('the calendar feed address', () => {
  it('is the path on the origin the page came from', () => {
    expect(feedAddress('/api/calendar/abc.ics', 'https://kitchen.test')).toBe('https://kitchen.test/api/calendar/abc.ics')
    expect(feedAddress('/api/calendar/abc.ics', 'http://localhost:5173')).toBe('http://localhost:5173/api/calendar/abc.ics')
  })

  it('is opened by calendar apps with webcal, whether the server is on https or http', () => {
    expect(subscribeAddress('https://kitchen.test/api/calendar/abc.ics')).toBe('webcal://kitchen.test/api/calendar/abc.ics')
    expect(subscribeAddress('http://localhost:5173/api/calendar/abc.ics')).toBe('webcal://localhost:5173/api/calendar/abc.ics')
  })

  it('says the day it was turned on', () => {
    expect(sinceWords('2026-12-11T12:00:00Z')).toBe('11 December 2026')
  })
})
