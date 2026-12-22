import { describe, expect, it } from 'vitest'
import { createExactQuantity, findUnit, createRangeQuantity, createRational, ratioToString, toTaste, type Quantity } from '@/kitchen'
import type { Ingredient, IngredientGroup } from './recipeModel'
import { listAnchorLines, parsePositiveAmount, listUnitChoices, findWeightBridge } from './scaleFromIngredient'

const makeLine = (id: string, quantity: Quantity | null): Ingredient => ({ id, text: id, food: null, note: null, quantity })
const makeGroup = (...ingredients: Ingredient[]): IngredientGroup => ({ id: 'g', title: null, ingredients })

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
    expect(ratioToString(parsePositiveAmount(text)!)).toBe(expected)
  })

  it.each(['', 'abc', '0', '0.0', '0/3', '-1', '1.2345', '1/0', '1 1', '1/2/3', '2 lb', '1,5', '1e3', '1 3/2x'])('refuses "%s"', (text) => {
    expect(parsePositiveAmount(text)).toBeNull()
  })
})

describe('listAnchorLines', () => {
  it('keeps the lines with an amount, in recipe order across groups', () => {
    const lines = listAnchorLines([
      makeGroup(makeLine('a', createExactQuantity(createRational(2n), findUnit('cup'))), makeLine('b', null), makeLine('c', toTaste())),
      makeGroup(makeLine('d', createExactQuantity(createRational(0n), findUnit('g'))), makeLine('e', createRangeQuantity(createRational(1n), createRational(2n))), makeLine('f', createExactQuantity(createRational(3n)))),
    ])

    expect(lines.map((l) => l.id)).toEqual(['a', 'e', 'f'])
  })

  it('is empty when no line has an amount', () => {
    expect(listAnchorLines([makeGroup(makeLine('a', null), makeLine('b', toTaste()))])).toEqual([])
  })
})

describe('listUnitChoices', () => {
  const codes = (quantity: Quantity) => listUnitChoices(quantity).map((choice) => choice.value)

  it('lists the weight units', () => {
    expect(codes(createExactQuantity(createRational(1n), findUnit('lb')))).toEqual(['oz', 'lb', 'g', 'kg'])
  })

  it('adds the line own unit when it is another volume', () => {
    expect(codes(createExactQuantity(createRational(1n), findUnit('qt')))).toEqual(['tsp', 'tbsp', 'cup', 'floz', 'ml', 'l', 'qt', 'oz', 'lb', 'g', 'kg'])
  })

  it('labels fluid ounces, millilitres and litres as people write them', () => {
    expect(listUnitChoices(createExactQuantity(createRational(1n), findUnit('cup'))).map((choice) => choice.label)).toEqual(['tsp', 'tbsp', 'cup', 'fl oz', 'mL', 'L', 'oz', 'lb', 'g', 'kg'])
  })

  it('lists count then the weight units for a count', () => {
    expect(listUnitChoices(createExactQuantity(createRational(2n)))).toEqual([
      { label: 'count', value: '' },
      { label: 'oz', value: 'oz' },
      { label: 'lb', value: 'lb' },
      { label: 'g', value: 'g' },
      { label: 'kg', value: 'kg' },
    ])
  })

  it('lists the volume units then the weight units', () => {
    expect(codes(createExactQuantity(createRational(1n), findUnit('cup')))).toEqual(['tsp', 'tbsp', 'cup', 'floz', 'ml', 'l', 'oz', 'lb', 'g', 'kg'])
  })
})

describe('findWeightBridge', () => {
  const makeEggs = (weight?: Ingredient['weight']): Ingredient => ({ ...makeLine('eggs', createExactQuantity(createRational(3n))), weight })
  const makeFlour = (weight?: Ingredient['weight']): Ingredient => ({ ...makeLine('flour', createExactQuantity(createRational(2n), findUnit('cup'))), weight })

  it('takes the line weight, marked as an estimate when it is USDA', () => {
    expect(findWeightBridge(makeEggs({ grams: createRational(150n) }), 'g')).toMatchObject({ kind: 'weight', text: '~150 g', estimate: true })
  })

  it('shows a household weight with no estimate mark', () => {
    expect(findWeightBridge(makeEggs({ grams: createRational(180n), source: 'household' }), 'g')).toMatchObject({ kind: 'weight', text: '180 g', estimate: false })
  })

  it('shows only the low end of a range weight, the one the factor uses', () => {
    expect(findWeightBridge(makeEggs({ grams: createRational(100n), gramsTo: createRational(150n) }), 'g')).toMatchObject({ text: '~100 g' })
  })

  it('shows the weight in ounces for ounces and pounds', () => {
    expect(findWeightBridge(makeFlour({ grams: createRational(250n) }), 'oz')).toMatchObject({ text: '~9 oz' })
  })

  it('asks what one weighs when the line has no weight', () => {
    expect(findWeightBridge(makeEggs(), 'lb')).toEqual({ kind: 'each', per: '' })
    expect(findWeightBridge(makeFlour(), 'g')).toEqual({ kind: 'each', per: '1 cup' })
  })

  it('has none while the unit is the count or a volume, or when the line is a weight', () => {
    expect(findWeightBridge(makeEggs({ grams: createRational(150n) }), '').kind).toBe('none')
    expect(findWeightBridge(makeFlour({ grams: createRational(250n) }), 'cup').kind).toBe('none')
    expect(findWeightBridge(makeLine('thighs', createExactQuantity(createRational(1n), findUnit('lb'))), 'g').kind).toBe('none')
  })
})
