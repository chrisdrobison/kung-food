import type { PantryDetail, ShoppingItemDetail, StockState } from '@/api'
import { getFoodKey, isSameStock, type PantryFood } from '@/features/pantry/pantryFoods'

interface Food {
  foodId?: string | null
  name: string
}

/** What the pantry says of a food over all its places: Have when any has it, else Low, else Out; null when it is not held. */
export function findPantryState(pantry: PantryDetail | null, food: Food): StockState | null {
  const states = (pantry?.locations ?? []).flatMap((location) => location.stock.filter((stock) => isSameStock(stock, food)).map((stock) => stock.state))
  return (['Have', 'Low', 'Out'] as const).find((state) => states.includes(state)) ?? null
}

export interface LowFood extends PantryFood {
  state: 'Low' | 'Out'
}

/** The foods that are low or out and not on the list: those out first, then by name. */
export function listLowFoods(pantry: PantryDetail | null, items: readonly ShoppingItemDetail[]): LowFood[] {
  const foods = new Map<string, LowFood>()
  for (const stock of (pantry?.locations ?? []).flatMap((location) => location.stock)) {
    const food = { foodId: stock.foodId, name: stock.name }
    const state = findPantryState(pantry, food)
    if (state !== 'Low' && state !== 'Out') continue
    if (items.some((item) => isSameStock(food, { foodId: item.foodId, name: item.text }))) continue
    const held = { ...(stock.foodId ? { id: stock.foodId } : {}), name: stock.name, state }
    foods.set(getFoodKey(held), held)
  }
  return [...foods.values()].sort((a, b) => Number(b.state === 'Out') - Number(a.state === 'Out') || a.name.localeCompare(b.name))
}
