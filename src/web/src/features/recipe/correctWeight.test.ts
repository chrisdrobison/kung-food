import { describe, expect, it } from 'vitest'
import { createRational } from '@/kitchen'
import { formatBasisFood, formatGramsInput } from './correctWeight'

const makeBasis = (measure: string, preparation: string | null = null) => ({ measure, preparation, grams: createRational(1n) })

describe('the sentence a weight is corrected in', () => {
  it('puts the amount of one, the measure, the preparation and then the food', () => {
    expect(formatBasisFood(makeBasis('cup'), 'Flour')).toBe('1 cup flour')
    expect(formatBasisFood(makeBasis('cup', 'sifted'), 'Flour')).toBe('1 cup sifted flour')
    expect(formatBasisFood(makeBasis('tbsp', 'chopped'), 'Green onion')).toBe('1 tbsp chopped green onion')
    expect(formatBasisFood(makeBasis('floz'), 'Milk')).toBe('1 fl oz milk')
  })

  it('names a size or a piece the way a recipe does', () => {
    expect(formatBasisFood(makeBasis('large'), 'Egg')).toBe('1 large egg')
    expect(formatBasisFood(makeBasis('clove'), 'Garlic')).toBe('1 clove garlic')
    expect(formatBasisFood(makeBasis('stick'), 'Butter')).toBe('1 stick butter')
  })

  it('leaves out "each"', () => {
    expect(formatBasisFood(makeBasis('each'), 'Egg')).toBe('1 egg')
  })
})

describe('the grams in the input', () => {
  it('shows the exact grams to a tenth with no trailing zero', () => {
    expect(formatGramsInput(createRational(125n))).toBe('125')
    expect(formatGramsInput(createRational(15n, 2n))).toBe('7.5')
    expect(formatGramsInput(createRational(1n, 10n))).toBe('0.1')
  })

  it('rounds half up to a tenth', () => {
    expect(formatGramsInput(createRational(80n, 3n))).toBe('26.7')
    expect(formatGramsInput(createRational(1n, 20n))).toBe('0.1')
    expect(formatGramsInput(createRational(1n, 30n))).toBe('0')
    expect(formatGramsInput(createRational(1999n, 1000n))).toBe('2')
  })
})
