import type { PantryDetail, PantryLocationDetail, PantryStockDetail } from '@/api'
import { addDays } from '@/features/planning/weekDates'
import { formatUseByWords, type UseByTone } from './pantryUseBy'

const dueSoonDays = 7

export interface Tile {
  id: string
  name: string
  words: string
  tone: UseByTone
}

/** The stocks that are not out and are due in the next 7 days, today counted, or past: soonest first, then by name. */
export function listDueSoonStocks(pantry: PantryDetail, today: string): { stock: PantryStockDetail; location: PantryLocationDetail }[] {
  const last = addDays(today, dueSoonDays - 1)
  return pantry.locations
    .flatMap((location) => location.stock.map((stock) => ({ stock, location })))
    .filter(({ stock }) => stock.state !== 'Out' && !!stock.useBy && stock.useBy <= last)
    .sort((a, b) => a.stock.useBy!.localeCompare(b.stock.useBy!) || a.stock.name.localeCompare(b.stock.name))
}

export const listTiles = (pantry: PantryDetail, today: string): Tile[] =>
  listDueSoonStocks(pantry, today).map(({ stock }) => {
    const { text: words, tone } = formatUseByWords(stock.useBy, today)!
    return { id: stock.id, name: stock.name, words, tone }
  })
