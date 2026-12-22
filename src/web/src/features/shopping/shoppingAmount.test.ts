import { describe, expect, it } from 'vitest'
import type { ShoppingAmountDetail } from '@/api'
import { formatAisleTitle, formatShownAmount, listRecipes } from './shoppingAmount'
import { makeFraction } from '@/test/recipeFakes'

describe('formatShownAmount', () => {
  it('shows an exact volume in the chosen unit system, unmarked', () => {
    const amount: ShoppingAmountDetail = {
      parts: [{ quantity: { numerator: 4258588257, denominator: 16000000 }, unit: 'ml' }],
      estimate: false,
    }

    expect(formatShownAmount(amount, 'us')).toEqual({ text: '1 cup + 2 tbsp', estimate: false })
    expect(formatShownAmount(amount, 'metric').estimate).toBe(false)
  })

  it('marks an estimate with a tilde whatever the unit system', () => {
    const amount: ShoppingAmountDetail = { parts: [{ quantity: makeFraction(325), unit: 'g' }], estimate: true, source: 'usda' }

    expect(formatShownAmount(amount, 'us')).toEqual({ text: '~330 g', estimate: true })
  })

  it('joins parts with a plus and shows a count and a range', () => {
    const amount: ShoppingAmountDetail = { parts: [{ quantity: makeFraction(1), quantityTo: makeFraction(2), unit: 'cup' }, { quantity: makeFraction(3) }], estimate: false }

    expect(formatShownAmount(amount, 'us').text).toBe('1 to 2 cups + 3')
  })

  it('shows nothing for an item with no amount or an unknown unit', () => {
    expect(formatShownAmount({ parts: [], estimate: false }, 'us').text).toBe('')
    expect(formatShownAmount({ parts: [{ quantity: makeFraction(1), unit: 'furlong' }], estimate: false }, 'us').text).toBe('')
  })
})

describe('listRecipes', () => {
  it('names each recipe once in the order added and skips hand-added contributions', () => {
    const item = {
      id: 'i',
      text: 'Flour',
      checked: false,
      amount: { parts: [], estimate: false },
      contributions: [
        { id: '1', lineText: 'a', scale: makeFraction(1), recipeId: 'r1', recipeTitle: 'Bread' },
        { id: '2', lineText: 'b', scale: makeFraction(1) },
        { id: '3', lineText: 'c', scale: makeFraction(1), recipeId: 'r1', recipeTitle: 'Bread' },
        { id: '4', lineText: 'd', scale: makeFraction(1), recipeId: 'r2', recipeTitle: 'Cake' },
      ],
    }

    expect(listRecipes(item)).toEqual([
      { id: 'r1', title: 'Bread' },
      { id: 'r2', title: 'Cake' },
    ])
  })
})

describe('formatAisleTitle', () => {
  it('says an aisle in words and calls the unknown ones Other', () => {
    expect(formatAisleTitle('DairyAndEggs')).toBe('Dairy and Eggs')
    expect(formatAisleTitle(undefined)).toBe('Other')
  })
})
