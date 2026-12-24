import { describe, expect, it } from 'vitest'
import type { PantryDetail, PantryStockDetail, ShoppingItemDetail, ShoppingListDetail, StockState } from '@/api'
import { describeLowLine } from './pantryLowLine'

const stock = (name: string, state: StockState, id = name): PantryStockDetail => ({ id, foodId: name.toLowerCase(), name, state })
const pantry = (...held: PantryStockDetail[]): PantryDetail => ({ version: 1, locations: [{ id: 'a', name: 'Fridge', stock: held }] })
const list = (...names: string[]): ShoppingListDetail => ({
  version: 1,
  aisles: [{ aisle: 'Other', items: names.map((name) => ({ id: name, foodId: name.toLowerCase(), text: name, checked: true }) as ShoppingItemDetail) }],
})
const four = pantry(stock('Eggs', 'Low'), stock('Flour', 'Low'), stock('Beans', 'Low'), stock('Masala', 'Out'), stock('Rice', 'Have'))
const read = (held: PantryDetail, shopping: ShoppingListDetail | null) => {
  const line = describeLowLine(held, shopping)
  return line && { words: line.count + line.rest, button: line.button, add: line.add }
}

describe('the line about what is low or out', () => {
  it.each([
    [[], 'item', '4 items are low or out.', 'Add 4 to shopping'],
    [['Flour'], '', '4 items are low or out, and 1 is on your list.', 'Add 3 to shopping'],
    [['Flour', 'Beans', 'Masala'], '', '4 items are low or out, and 3 are on your list.', 'Add eggs to shopping'],
    [['Flour', 'Beans', 'Masala', 'Eggs'], '', '4 items are low or out, and all are on your list.', null],
  ])('with %j on the list', (onList, _, words, button) => {
    expect(read(four, list(...onList))).toMatchObject({ words, button })
  })

  it('names what the button adds, counting a ticked item in the cart as on the list', () => {
    expect(read(four, list('Flour', 'Beans', 'Masala'))!.add).toEqual(['Eggs'])
  })

  it('speaks of one item', () => {
    expect(read(pantry(stock('Eggs', 'Low')), list())).toEqual({ words: '1 item is low or out.', button: 'Add eggs to shopping', add: ['Eggs'] })
    expect(read(pantry(stock('Eggs', 'Out')), list('Eggs'))).toMatchObject({ words: '1 item is low or out, and it is on your list.', button: null })
  })

  it('has the count only and no button when the list could not be read', () => {
    expect(read(four, null)).toEqual({ words: '4 items are low or out.', button: null, add: [] })
  })

  it('counts an item held in two places once, and not at all when one place has it', () => {
    const twice = pantry(stock('Eggs', 'Low', '1'), stock('Eggs', 'Out', '2'), stock('Milk', 'Out', '3'), stock('Milk', 'Have', '4'))

    expect(read(twice, list())!.words).toBe('1 item is low or out.')
  })

  it('says nothing when nothing is low or out', () => {
    expect(read(pantry(stock('Rice', 'Have')), list())).toBeNull()
  })
})
