import { describe, expect, it } from 'vitest'
import { ratio } from '@/kitchen'
import { basisFood, gramsInput } from './correctWeight'

const basis = (measure: string, preparation: string | null = null) => ({ measure, preparation, grams: ratio(1n) })

describe('the sentence a weight is corrected in', () => {
  it('puts the amount of one, the measure, the preparation and then the food', () => {
    expect(basisFood(basis('cup'), 'Flour')).toBe('1 cup flour')
    expect(basisFood(basis('cup', 'sifted'), 'Flour')).toBe('1 cup sifted flour')
    expect(basisFood(basis('tbsp', 'chopped'), 'Green onion')).toBe('1 tbsp chopped green onion')
    expect(basisFood(basis('floz'), 'Milk')).toBe('1 fl oz milk')
  })

  it('names a size or a piece the way a recipe does', () => {
    expect(basisFood(basis('large'), 'Egg')).toBe('1 large egg')
    expect(basisFood(basis('clove'), 'Garlic')).toBe('1 clove garlic')
    expect(basisFood(basis('stick'), 'Butter')).toBe('1 stick butter')
  })

  it('leaves out "each"', () => {
    expect(basisFood(basis('each'), 'Egg')).toBe('1 egg')
  })
})

describe('the grams in the input', () => {
  it('shows the exact grams to a tenth with no trailing zero', () => {
    expect(gramsInput(ratio(125n))).toBe('125')
    expect(gramsInput(ratio(15n, 2n))).toBe('7.5')
    expect(gramsInput(ratio(1n, 10n))).toBe('0.1')
  })

  it('rounds half up to a tenth', () => {
    expect(gramsInput(ratio(80n, 3n))).toBe('26.7')
    expect(gramsInput(ratio(1n, 20n))).toBe('0.1')
    expect(gramsInput(ratio(1n, 30n))).toBe('0')
    expect(gramsInput(ratio(1999n, 1000n))).toBe('2')
  })
})
