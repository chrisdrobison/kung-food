import { describe, expect, it } from 'vitest'
import { exact, findUnit, range, ratio, ratioToString, toTaste, type Quantity } from '@/kitchen'
import type { Ingredient, IngredientGroup } from './recipeView'
import { anchorLines, readAmount, unitChoices } from './scaleFromIngredient'

const line = (id: string, quantity: Quantity | null): Ingredient => ({ id, text: id, food: null, note: null, quantity })
const group = (...ingredients: Ingredient[]): IngredientGroup => ({ id: 'g', title: null, ingredients })

describe('readAmount', () => {
  it.each([
    ['2', '2'],
    ['2.3', '23/10'],
    ['0.125', '1/8'],
    ['.5', '1/2'],
    ['3/4', '3/4'],
    ['1 1/2', '3/2'],
    ['  1  1/2 ', '3/2'],
    ['1000', '1000'],
  ])('reads %s', (text, expected) => {
    expect(ratioToString(readAmount(text)!)).toBe(expected)
  })

  it.each(['', 'abc', '0', '0.0', '0/3', '-1', '1.2345', '1/0', '1 1', '1/2/3', '2 lb', '1,5', '1e3', '1 3/2x'])('refuses "%s"', (text) => {
    expect(readAmount(text)).toBeNull()
  })
})

describe('anchorLines', () => {
  it('keeps the lines with an amount, in recipe order across groups', () => {
    const lines = anchorLines([
      group(line('a', exact(ratio(2n), findUnit('cup'))), line('b', null), line('c', toTaste())),
      group(line('d', exact(ratio(0n), findUnit('g'))), line('e', range(ratio(1n), ratio(2n))), line('f', exact(ratio(3n)))),
    ])

    expect(lines.map((l) => l.id)).toEqual(['a', 'e', 'f'])
  })

  it('is empty when no line has an amount', () => {
    expect(anchorLines([group(line('a', null), line('b', toTaste()))])).toEqual([])
  })
})

describe('unitChoices', () => {
  const codes = (quantity: Quantity) => unitChoices(quantity).map((choice) => choice.value)

  it('lists the weight units', () => {
    expect(codes(exact(ratio(1n), findUnit('lb')))).toEqual(['oz', 'lb', 'g', 'kg'])
  })

  it('lists the volume units', () => {
    expect(codes(exact(ratio(1n), findUnit('cup')))).toEqual(['tsp', 'tbsp', 'cup', 'floz', 'ml', 'l'])
  })

  it('adds the line own unit when it is another volume', () => {
    expect(codes(exact(ratio(1n), findUnit('qt')))).toEqual(['tsp', 'tbsp', 'cup', 'floz', 'ml', 'l', 'qt'])
  })

  it('labels fluid ounces, millilitres and litres as people write them', () => {
    expect(unitChoices(exact(ratio(1n), findUnit('cup'))).map((choice) => choice.label)).toEqual(['tsp', 'tbsp', 'cup', 'fl oz', 'mL', 'L'])
  })

  it('is empty for a count', () => {
    expect(unitChoices(exact(ratio(2n)))).toEqual([])
  })
})
