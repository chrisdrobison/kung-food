import { describe, expect, it } from 'vitest'
import { formatDayWords } from './formatDayWords'

// 24 December 2026 is a Thursday.
const now = new Date(2026, 11, 24, 0, 10)
const buildTimeAt = (day: number, hour = 12, minute = 0, month = 11, year = 2026) => new Date(year, month, day, hour, minute).toISOString()

describe('the day of a time in words', () => {
  it('says Today, Yesterday and a weekday by the local day, and a date from a week back', () => {
    expect(formatDayWords(buildTimeAt(24, 0, 5), now)).toBe('Today')
    expect(formatDayWords(buildTimeAt(23, 23, 50), now)).toBe('Yesterday')
    expect(formatDayWords(buildTimeAt(18), now)).toBe('Friday')
    expect(formatDayWords(buildTimeAt(17), now)).toBe('17 December')
  })

  it('gives the year when it is not this one, and a date for another day that is later than now', () => {
    expect(formatDayWords(buildTimeAt(2, 12, 0, 2, 2025), now)).toBe('2 March 2025')
    expect(formatDayWords(buildTimeAt(25), now)).toBe('25 December')
  })
})
