import { describe, expect, it } from 'vitest'
import { Units, convertTo, exact, range, ratio, ratioToString, scale, toTaste } from './index'

describe('Quantity', () => {
  it('scales exactly, with no floating-point drift', () => {
    const thirded = scale(exact(ratio(1n), Units.Cup), ratio(1n, 3n))
    const restored = scale(thirded, ratio(3n))
    expect(ratioToString(restored.lo)).toBe('1')
  })

  it('converts within a dimension exactly', () => {
    const converted = convertTo(exact(ratio(1n), Units.Cup), Units.Teaspoon)
    expect(ratioToString(converted.lo)).toBe('48')
  })

  it('keeps to-taste unchanged when scaled', () => {
    expect(scale(toTaste(), ratio(2n)).kind).toBe('toTaste')
  })

  it('refuses a negative amount, a negative factor and an inverted range', () => {
    expect(() => exact(ratio(-1n))).toThrow()
    expect(() => scale(exact(ratio(1n)), ratio(-1n))).toThrow()
    expect(() => range(ratio(2n), ratio(1n))).toThrow()
  })

  it('refuses to convert between dimensions without a density', () => {
    expect(() => convertTo(exact(ratio(1n), Units.Cup), Units.Gram)).toThrow()
  })
})
