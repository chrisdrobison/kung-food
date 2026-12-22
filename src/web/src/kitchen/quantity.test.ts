import { describe, expect, it } from 'vitest'
import { Units, convertTo, createExactQuantity, createRangeQuantity, createRational, ratioToString, scale, toTaste } from './index'

describe('Quantity', () => {
  it('scales exactly, with no floating-point drift', () => {
    const thirded = scale(createExactQuantity(createRational(1n), Units.Cup), createRational(1n, 3n))
    const restored = scale(thirded, createRational(3n))
    expect(ratioToString(restored.lo)).toBe('1')
  })

  it('converts within a dimension exactly', () => {
    const converted = convertTo(createExactQuantity(createRational(1n), Units.Cup), Units.Teaspoon)
    expect(ratioToString(converted.lo)).toBe('48')
  })

  it('keeps to-taste unchanged when scaled', () => {
    expect(scale(toTaste(), createRational(2n)).kind).toBe('toTaste')
  })

  it('refuses a negative amount, a negative factor and an inverted range', () => {
    expect(() => createExactQuantity(createRational(-1n))).toThrow()
    expect(() => scale(createExactQuantity(createRational(1n)), createRational(-1n))).toThrow()
    expect(() => createRangeQuantity(createRational(2n), createRational(1n))).toThrow()
  })

  it('refuses to convert between dimensions without a density', () => {
    expect(() => convertTo(createExactQuantity(createRational(1n), Units.Cup), Units.Gram)).toThrow()
  })
})
