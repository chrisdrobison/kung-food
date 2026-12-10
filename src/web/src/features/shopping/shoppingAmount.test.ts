import { describe, expect, it } from 'vitest'
import type { ShoppingAmountDetail } from '@/api'
import { aisleTitle, amountShown, recipesOf } from './shoppingAmount'

const frac = (numerator: number, denominator = 1) => ({ numerator, denominator })

describe('amountShown', () => {
  it('shows an exact volume in the chosen unit system, unmarked', () => {
    const amount: ShoppingAmountDetail = {
      parts: [{ quantity: { numerator: 4258588257, denominator: 16000000 }, unit: 'ml' }],
      estimate: false,
    }

    expect(amountShown(amount, 'us')).toEqual({ text: '1 cup + 2 tbsp', estimate: false })
    expect(amountShown(amount, 'metric').estimate).toBe(false)
  })

  it('marks an estimate with a tilde whatever the unit system', () => {
    const amount: ShoppingAmountDetail = { parts: [{ quantity: frac(325), unit: 'g' }], estimate: true, source: 'usda' }

    expect(amountShown(amount, 'us')).toEqual({ text: '~330 g', estimate: true })
  })

  it('joins parts with a plus and shows a count and a range', () => {
    const amount: ShoppingAmountDetail = { parts: [{ quantity: frac(1), quantityTo: frac(2), unit: 'cup' }, { quantity: frac(3) }], estimate: false }

    expect(amountShown(amount, 'us').text).toBe('1 to 2 cups + 3')
  })

  it('shows nothing for an item with no amount or an unknown unit', () => {
    expect(amountShown({ parts: [], estimate: false }, 'us').text).toBe('')
    expect(amountShown({ parts: [{ quantity: frac(1), unit: 'furlong' }], estimate: false }, 'us').text).toBe('')
  })
})

describe('recipesOf', () => {
  it('names each recipe once in the order added and skips hand-added contributions', () => {
    const item = {
      id: 'i',
      text: 'Flour',
      checked: false,
      amount: { parts: [], estimate: false },
      contributions: [
        { id: '1', lineText: 'a', scale: frac(1), recipeId: 'r1', recipeTitle: 'Bread' },
        { id: '2', lineText: 'b', scale: frac(1) },
        { id: '3', lineText: 'c', scale: frac(1), recipeId: 'r1', recipeTitle: 'Bread' },
        { id: '4', lineText: 'd', scale: frac(1), recipeId: 'r2', recipeTitle: 'Cake' },
      ],
    }

    expect(recipesOf(item)).toEqual([
      { id: 'r1', title: 'Bread' },
      { id: 'r2', title: 'Cake' },
    ])
  })
})

describe('aisleTitle', () => {
  it('says an aisle in words and calls the unknown ones Other', () => {
    expect(aisleTitle('DairyAndEggs')).toBe('Dairy and Eggs')
    expect(aisleTitle(undefined)).toBe('Other')
  })
})
