import { describe, expect, it } from 'vitest'
import type { MenuTimelineEntryDetail } from '@/api'
import { findNextStep, formatClockTime, formatHourLabel, formatStampTime, formatTimeUntil, isOnTheDay, readStamp } from './menuTimes'

const makeEntry = (at: string, kind: MenuTimelineEntryDetail['kind'], title?: string, dishId?: string): MenuTimelineEntryDetail => ({ at, kind, title, dishId })

const newYear = [
  makeEntry('2026-12-31T15:00:00', 'Start', 'Lemon cake', 'c'),
  makeEntry('2026-12-31T16:00:00', 'Start', 'Roast lamb', 'l'),
  makeEntry('2026-12-31T16:20:00', 'StartCooking', 'Roast lamb', 'l'),
  makeEntry('2026-12-31T18:15:00', 'Start', 'Soup', 's'),
  makeEntry('2026-12-31T19:00:00', 'Serve'),
]

describe('a menu time', () => {
  it.each([
    ['00:30', '12:30 am'],
    ['09:05', '9:05 am'],
    ['12:00', '12:00 pm'],
    ['19:00', '7:00 pm'],
  ])('writes %s on the 12-hour clock', (time, words) => {
    expect(formatClockTime(`2026-12-31T${time}:00`)).toBe(words)
    expect(formatClockTime(time)).toBe(words)
  })

  it.each([
    [0, '12 am'],
    [12, '12 pm'],
    [14, '2 pm'],
  ])('writes the hour %i as %s', (hour, words) => {
    expect(formatHourLabel(hour)).toBe(words)
  })

  it('has its day when it is before the serving day, with the date more than six days before', () => {
    expect(formatStampTime('2026-12-31T16:00:00', '2026-12-31')).toBe('4:00 pm')
    expect(formatStampTime('2026-12-30T19:00:00', '2026-12-31')).toBe('Wed 7:00 pm')
    expect(formatStampTime('2026-12-25T19:00:00', '2026-12-31')).toBe('Fri 7:00 pm')
    expect(formatStampTime('2026-12-24T19:00:00', '2026-12-31')).toBe('Thu 24 Dec, 7:00 pm')
  })

  it('says how long until a time', () => {
    expect(formatTimeUntil('2026-12-31T16:20:00', '2026-12-31T16:10:00')).toBe('in 10 min')
    expect(formatTimeUntil('2026-12-31T17:20:00', '2026-12-31T16:10:00')).toBe('in 1 hr 10 min')
    expect(formatTimeUntil('2026-12-31T16:20:00', '2026-12-31T16:20:00')).toBe('now')
  })

  it('reads the device clock as a local stamp to the minute', () => {
    expect(readStamp(new Date(2026, 11, 31, 16, 10, 45))).toBe('2026-12-31T16:10:00')
  })
})

describe('the day of a menu', () => {
  it('runs from midnight of the day of the first start until serving', () => {
    expect(isOnTheDay(newYear, '2026-12-30T23:59:00')).toBe(false)
    expect(isOnTheDay(newYear, '2026-12-31T00:00:00')).toBe(true)
    expect(isOnTheDay(newYear, '2026-12-31T19:00:00')).toBe(true)
    expect(isOnTheDay(newYear, '2026-12-31T19:01:00')).toBe(false)
    expect(isOnTheDay([makeEntry('2026-12-31T19:00:00', 'Serve')], '2026-12-31T18:00:00')).toBe(false)
  })

  it('says what comes next, keeps it for its minute and then moves on', () => {
    expect(findNextStep(newYear, '2026-12-31T16:10:00')).toEqual({ words: 'Start cooking Roast lamb', when: '4:20 pm, in 10 min', at: '2026-12-31T16:20:00' })
    expect(findNextStep(newYear, '2026-12-31T16:20:00')?.when).toBe('4:20 pm, now')
    expect(findNextStep(newYear, '2026-12-31T16:21:00')?.words).toBe('Start Soup')
    expect(findNextStep(newYear, '2026-12-31T18:30:00')).toEqual({ words: 'Serve', when: '7:00 pm, in 30 min', at: '2026-12-31T19:00:00' })
    expect(findNextStep(newYear, '2026-12-31T19:01:00')).toBeNull()
  })

  it('names everything at the same minute', () => {
    const both = [makeEntry('2026-12-31T16:00:00', 'Start', 'Soup', 's'), makeEntry('2026-12-31T16:00:00', 'StartCooking', 'Ham', 'h'), makeEntry('2026-12-31T16:00:00', 'Start', 'Rice', 'r'), makeEntry('2026-12-31T17:00:00', 'Serve')]

    expect(findNextStep(both, '2026-12-31T15:00:00')?.words).toBe('Start Soup, start cooking Ham and start Rice')
  })

  it('says the day of a next step that is not today', () => {
    const overNight = [makeEntry('2026-12-30T19:00:00', 'Start', 'Ham', 'h'), makeEntry('2026-12-31T10:00:00', 'Serve')]

    expect(findNextStep(overNight, '2026-12-30T20:00:00')?.when).toBe('Thu 10:00 am, in 14 hr')
  })
})
