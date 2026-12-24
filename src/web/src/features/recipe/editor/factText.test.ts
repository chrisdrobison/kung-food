import { describe, expect, it } from 'vitest'
import { formatMakes, readMakes, readTime } from './factText'

const sent = (text: string) => {
  const reading = readMakes(text)
  if (!reading.ok) return reading.message
  return reading.value
}
const fraction = (numerator: number, denominator = 1) => ({ numerator, denominator })

describe('reading what a recipe makes', () => {
  it.each([
    ['9 squares', fraction(9), null, 'squares'],
    ['6 servings', fraction(6), null, 'servings'],
    ['6 to 8 servings', fraction(6), fraction(8), 'servings'],
    ['6-8 servings', fraction(6), fraction(8), 'servings'],
    ['1 1/2 dozen', fraction(3, 2), null, 'dozen'],
    ['½ cup', fraction(1, 2), null, 'cup'],
    ['4', fraction(4), null, 'servings'],
    ['one big pie', null, null, 'one big pie'],
    ['24 - 2 inch cookies', fraction(24), null, '- 2 inch cookies'],
  ])('reads %s', (text, amount, amountTo, unit) => {
    expect(sent(text)).toEqual({ amount, amountTo, unit })
  })

  it('reads nothing from empty text', () => {
    expect(sent('  ')).toBeNull()
  })

  it.each([
    ['0 servings', 'above 0'],
    ['200000 cookies', '100000 or less'],
    ['6 to 6 servings', 'above the first one'],
    ['8 to 6 servings', 'above the first one'],
    ['2 to ½ cups', 'above the first one'],
    ['x'.repeat(61), '60 characters'],
  ])('refuses %s', (text, words) => {
    expect(sent(text)).toContain(words)
  })

  it('writes a stored yield out in words', () => {
    expect(formatMakes({ amount: fraction(6), amountTo: null, unit: null })).toBe('6 servings')
    expect(formatMakes({ amount: fraction(6), amountTo: fraction(8), unit: 'servings' })).toBe('6 to 8 servings')
    expect(formatMakes({ amount: fraction(3, 2), amountTo: null, unit: 'dozen' })).toBe('1 1/2 dozen')
    expect(formatMakes({ amount: null, amountTo: null, unit: 'one pie' })).toBe('one pie')
    expect(formatMakes(null)).toBe('')
  })
})

describe('reading a time', () => {
  it.each([
    ['45', 45],
    ['45 min', 45],
    ['90 minutes', 90],
    ['1 hr', 60],
    ['1 hr 15 min', 75],
    ['1h 15m', 75],
    ['1.5 hours', 90],
    ['8.3 hours', 498],
    ['1 1/2 hours', 90],
    ['½ hour', 30],
    ['1 hour, 15 minutes', 75],
    ['1 hr 15', 75],
    ['1h15', 75],
    ['1:30', 90],
    ['1 hour and 5 minutes', 65],
    ['10080', 10080],
    ['', null],
  ])('reads %s', (text, minutes) => {
    expect(readTime(text)).toEqual({ ok: true, minutes })
  })

  it.each(['soon', '0', '1.5', '10081', '-3', '1 hr soon', '1 to 2 hours', '1:75'])('refuses %s', (text) => {
    expect(readTime(text)).toEqual({ ok: false })
  })
})
