import { describe, expect, it } from 'vitest'
import { formatDateInWords, parseScaleFraction, formatScaleText, formatTimesCooked, formatTimeSince } from './cookLog'

describe('the date a recipe was cooked in words', () => {
  const today = '2026-12-10'

  it('says today and yesterday', () => {
    expect(formatTimeSince('2026-12-10', today)).toBe('today')
    expect(formatTimeSince('2026-12-09', today)).toBe('yesterday')
  })

  it('counts days, then weeks, then gives the date', () => {
    expect(formatTimeSince('2026-12-07', today)).toBe('3 days ago')
    expect(formatTimeSince('2026-11-19', today)).toBe('3 weeks ago')
    expect(formatTimeSince('2026-06-01', today)).toBe('on 1 June 2026')
  })

  it('writes a date out in full', () => {
    expect(formatDateInWords('2026-12-03')).toBe('3 December 2026')
  })

  it('reads a date after today as today', () => {
    expect(formatTimeSince('2026-12-11', today)).toBe('today')
  })
})

describe('the scale of a cook', () => {
  it('reads an exact fraction as the recipe page keeps it', () => {
    expect(formatScaleText({ numerator: 1, denominator: 1 })).toBe('1')
    expect(formatScaleText({ numerator: 2, denominator: 4 })).toBe('1/2')
  })

  it('turns what was typed back into a fraction, or refuses it', () => {
    expect(parseScaleFraction('2')).toEqual({ numerator: 2, denominator: 1 })
    expect(parseScaleFraction(' 3 / 2 ')).toEqual({ numerator: 3, denominator: 2 })
    expect(parseScaleFraction('0')).toBeNull()
    expect(parseScaleFraction('1/0')).toBeNull()
    expect(parseScaleFraction('1.5')).toBeNull()
  })
})

describe('how many times', () => {
  it('says once, then a count', () => {
    expect(formatTimesCooked(1)).toBe('Cooked once')
    expect(formatTimesCooked(3)).toBe('Cooked 3 times')
  })
})
