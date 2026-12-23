import { describe, expect, it } from 'vitest'
import { addDays, formatShortDay, isDate, isMonday, getTodayDate, getMonday, formatPlannedDay, formatWeekdayNumber, listWeekDays, formatWeekInWords } from './weekDates'

describe('week dates', () => {
  it('finds the Monday of any day of the week', () => {
    expect(getMonday('2026-12-14')).toBe('2026-12-14')
    expect(getMonday('2026-12-15')).toBe('2026-12-14')
    expect(getMonday('2026-12-20')).toBe('2026-12-14')
    expect(getMonday('2026-12-21')).toBe('2026-12-21')
  })

  it('crosses the end of a month and of a year', () => {
    expect(getMonday('2026-12-31')).toBe('2026-12-28')
    expect(getMonday('2027-01-01')).toBe('2026-12-28')
    expect(getMonday('2024-03-01')).toBe('2024-02-26')
    expect(listWeekDays('2026-12-28')).toEqual([
      '2026-12-28',
      '2026-12-29',
      '2026-12-30',
      '2026-12-31',
      '2027-01-01',
      '2027-01-02',
      '2027-01-03',
    ])
  })

  it('adds days across a leap day and a daylight saving change', () => {
    expect(addDays('2024-02-28', 2)).toBe('2024-03-01')
    expect(addDays('2026-03-29', 1)).toBe('2026-03-30')
    expect(addDays('2026-10-25', 1)).toBe('2026-10-26')
    expect(addDays('2026-12-14', -7)).toBe('2026-12-07')
  })

  it('knows a Monday and a real date', () => {
    expect(isMonday('2026-12-14')).toBe(true)
    expect(isMonday('2026-12-13')).toBe(false)
    expect(isDate('2026-02-30')).toBe(false)
    expect(isDate('tomorrow')).toBe(false)
    expect(isDate('2026-12-14')).toBe(true)
  })

  it('takes today from the device clock, not from UTC', () => {
    expect(getTodayDate(new Date(2026, 11, 31, 23, 30))).toBe('2026-12-31')
    expect(getTodayDate(new Date(2027, 0, 1, 0, 5))).toBe('2027-01-01')
  })

  it('says a week with its year only when it is not wholly in this year, in full and short', () => {
    const today = '2026-12-22'
    expect(formatWeekInWords('2026-12-21', today)).toBe('21 to 27 December')
    expect(formatWeekInWords('2026-11-30', today)).toBe('30 November to 6 December')
    expect(formatWeekInWords('2026-12-28', today)).toBe('28 December 2026 to 3 January 2027')
    expect(formatWeekInWords('2027-01-04', today)).toBe('4 to 10 January 2027')
    expect(formatWeekInWords('2026-12-21', today, true)).toBe('21 to 27 Dec')
    expect(formatWeekInWords('2026-11-30', today, true)).toBe('30 Nov to 6 Dec')
    expect(formatWeekInWords('2026-12-28', today, true)).toBe('28 Dec 2026 to 3 Jan 2027')
    expect(formatWeekdayNumber('2026-12-27')).toBe('Sunday 27')
  })

  it('says when something is planned', () => {
    expect(formatShortDay('2026-12-14')).toBe('Mon 14')
    expect(formatPlannedDay('2026-12-17', '2026-12-14')).toBe('Thursday')
    expect(formatPlannedDay('2026-12-24', '2026-12-14')).toBe('Thursday 24 December')
  })
})
