import { describe, expect, it } from 'vitest'
import { createRational } from '@/kitchen'
import { formatAmount, readAmountText, toFraction } from './quantityText'

const read = (text: string) => {
  const reading = readAmountText(text)
  return reading.ok ? reading.amount : 'invalid'
}

describe('reading an amount', () => {
  it('reads whole numbers, fractions and mixed numbers exactly', () => {
    expect(read('2')).toEqual({ lo: createRational(2n), hi: undefined })
    expect(read('1/3')).toEqual({ lo: createRational(1n, 3n), hi: undefined })
    expect(read('1 1/2')).toEqual({ lo: createRational(3n, 2n), hi: undefined })
    expect(read('0.25')).toEqual({ lo: createRational(1n, 4n), hi: undefined })
  })

  it('reads a range', () => {
    expect(read('1 to 2')).toEqual({ lo: createRational(1n), hi: createRational(2n) })
    expect(read('1/2-1 1/2')).toEqual({ lo: createRational(1n, 2n), hi: createRational(3n, 2n) })
  })

  it('treats empty text as no amount', () => {
    expect(read('  ')).toBeUndefined()
  })

  it.each(['lots', '1 cup', '1/0', '3 to 2', '2 flour', '-1'])('refuses %s', (text) => {
    expect(read(text)).toBe('invalid')
  })
})

describe('writing an amount', () => {
  it.each([
    ['1 1/2', { lo: createRational(3n, 2n) }],
    ['1/3', { lo: createRational(1n, 3n) }],
    ['2', { lo: createRational(2n) }],
    ['1/2 to 1 1/2', { lo: createRational(1n, 2n), hi: createRational(3n, 2n) }],
  ])('shows %s, and reads it back unchanged', (text, amount) => {
    expect(formatAmount(amount)).toBe(text)
    expect(read(text)).toEqual({ hi: undefined, ...amount })
  })

  it('sends a ratio as numerator and denominator', () => {
    expect(toFraction(createRational(6n, 4n))).toEqual({ numerator: 3, denominator: 2 })
  })
})
