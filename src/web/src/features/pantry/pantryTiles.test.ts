import { describe, expect, it } from 'vitest'
import type { PantryDetail, PantryStockDetail, StockState } from '@/api'
import { listTiles } from './pantryTiles'

const today = '2026-12-16'
const stock = (name: string, useBy: string | undefined, state: StockState = 'Have'): PantryStockDetail => ({ id: name, name, state, useBy })
const pantry = (...held: PantryStockDetail[]): PantryDetail => ({
  version: 1,
  locations: [
    { id: 'a', name: 'Fridge', stock: held.filter((_, at) => at % 2 === 0) },
    { id: 'b', name: 'Freezer', stock: held.filter((_, at) => at % 2 === 1) },
  ],
})

describe('the tiles to use first', () => {
  it('are the items due past, today, tomorrow and in 6 days, soonest first, not one in 7 days or one that is out', () => {
    const tiles = listTiles(
      pantry(
        stock('Seven', '2026-12-23'),
        stock('Six', '2026-12-22', 'Low'),
        stock('Tomorrow', '2026-12-17'),
        stock('Out', '2026-12-16', 'Out'),
        stock('Today', '2026-12-16'),
        stock('Past', '2026-12-12'),
        stock('Undated', undefined),
      ),
      today,
    )

    expect(tiles.map(({ name, words, tone }) => [name, words, tone])).toEqual([
      ['Past', 'Use-by date was 12 Dec', 'bad'],
      ['Today', 'Use today', 'bad'],
      ['Tomorrow', 'Use by tomorrow', 'caution'],
      ['Six', 'Use by Tuesday', 'caution'],
    ])
  })

  it('go by name among those due the same day', () => {
    expect(listTiles(pantry(stock('Yogurt', today), stock('Cream', today)), today).map((tile) => tile.name)).toEqual(['Cream', 'Yogurt'])
  })
})
