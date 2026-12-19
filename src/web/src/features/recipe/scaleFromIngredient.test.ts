import { describe, expect, it } from 'vitest'
import { exact, findUnit, range, ratio, ratioToString, toTaste, type Quantity } from '@/kitchen'
import type { Ingredient, IngredientGroup } from './recipeView'
import { anchorLines, readAmount, unitChoices, weightBridge } from './scaleFromIngredient'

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

  it('adds the line own unit when it is another volume', () => {
    expect(codes(exact(ratio(1n), findUnit('qt')))).toEqual(['tsp', 'tbsp', 'cup', 'floz', 'ml', 'l', 'qt', 'oz', 'lb', 'g', 'kg'])
  })

  it('labels fluid ounces, millilitres and litres as people write them', () => {
    expect(unitChoices(exact(ratio(1n), findUnit('cup'))).map((choice) => choice.label)).toEqual(['tsp', 'tbsp', 'cup', 'fl oz', 'mL', 'L', 'oz', 'lb', 'g', 'kg'])
  })

  it('lists count then the weight units for a count', () => {
    expect(unitChoices(exact(ratio(2n)))).toEqual([
      { label: 'count', value: '' },
      { label: 'oz', value: 'oz' },
      { label: 'lb', value: 'lb' },
      { label: 'g', value: 'g' },
      { label: 'kg', value: 'kg' },
    ])
  })

  it('lists the volume units then the weight units', () => {
    expect(codes(exact(ratio(1n), findUnit('cup')))).toEqual(['tsp', 'tbsp', 'cup', 'floz', 'ml', 'l', 'oz', 'lb', 'g', 'kg'])
  })
})

describe('weightBridge', () => {
  const eggs = (weight?: Ingredient['weight']): Ingredient => ({ ...line('eggs', exact(ratio(3n))), weight })
  const flour = (weight?: Ingredient['weight']): Ingredient => ({ ...line('flour', exact(ratio(2n), findUnit('cup'))), weight })

  it('takes the line weight, marked as an estimate when it is USDA', () => {
    expect(weightBridge(eggs({ grams: ratio(150n) }), 'g')).toMatchObject({ kind: 'weight', text: '~150 g', estimate: true })
  })

  it('shows a household weight with no estimate mark', () => {
    expect(weightBridge(eggs({ grams: ratio(180n), source: 'household' }), 'g')).toMatchObject({ kind: 'weight', text: '180 g', estimate: false })
  })

  it('shows only the low end of a range weight, the one the factor uses', () => {
    expect(weightBridge(eggs({ grams: ratio(100n), gramsTo: ratio(150n) }), 'g')).toMatchObject({ text: '~100 g' })
  })

  it('shows the weight in ounces for ounces and pounds', () => {
    expect(weightBridge(flour({ grams: ratio(250n) }), 'oz')).toMatchObject({ text: '~9 oz' })
  })

  it('asks what one weighs when the line has no weight', () => {
    expect(weightBridge(eggs(), 'lb')).toEqual({ kind: 'each', per: '' })
    expect(weightBridge(flour(), 'g')).toEqual({ kind: 'each', per: '1 cup' })
  })

  it('has none while the unit is the count or a volume, or when the line is a weight', () => {
    expect(weightBridge(eggs({ grams: ratio(150n) }), '').kind).toBe('none')
    expect(weightBridge(flour({ grams: ratio(250n) }), 'cup').kind).toBe('none')
    expect(weightBridge(line('thighs', exact(ratio(1n), findUnit('lb'))), 'g').kind).toBe('none')
  })
})
