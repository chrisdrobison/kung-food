import { describe, expect, it } from 'vitest'
import type { PantryDetail, ShoppingItemDetail, StockState } from '@/api'
import { listLowFoods } from './lowFoods'

const makePantry = (...places: [string, StockState][][]): PantryDetail => ({
  version: 1,
  locations: places.map((stock, at) => ({
    id: `p${at}`,
    name: `Place ${at}`,
    stock: stock.map(([name, state]) => ({ id: `${at}-${name}`, foodId: name.toLowerCase(), name, state })),
  })),
})
const describeFoods = (pantry: PantryDetail, items: Partial<ShoppingItemDetail>[] = []) =>
  listLowFoods(pantry, items as ShoppingItemDetail[]).map((food) => `${food.name}: ${food.state}`)

describe('the low and out foods offered for the list', () => {
  it('lists those out first, then by name, and nothing that is Have anywhere', () => {
    const pantry = makePantry(
      [
        ['Milk', 'Low'],
        ['Eggs', 'Low'],
        ['Rice', 'Out'],
        ['Oil', 'Out'],
      ],
      [['Oil', 'Have']],
    )

    expect(describeFoods(pantry)).toEqual(['Rice: Out', 'Eggs: Low', 'Milk: Low'])
  })

  it('leaves out a food on the list, ticked or not, by its food or by its words', () => {
    const pantry = makePantry([
      ['Milk', 'Low'],
      ['Eggs', 'Low'],
    ])
    pantry.locations[0]!.stock.push({ id: 'own', name: 'Dog food', state: 'Out' })

    expect(describeFoods(pantry, [{ text: 'whole milk', foodId: 'milk', checked: true }, { text: 'dog  food' }])).toEqual(['Eggs: Low'])
  })
})
