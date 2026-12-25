import type { PantryDetail, ShoppingItemDetail, StockState } from '@/api'
import { getFoodKey, isSameStock, type PantryFood } from '@/features/pantry/pantryFoods'

interface Food {
  foodId?: string | null
  name: string
}

const pickBestState = (states: readonly StockState[]) => (['Have', 'Low', 'Out'] as const).find((state) => states.includes(state)) ?? null

/** What the pantry says of a food over all its places: Have when any has it, else Low, else Out; null when it is not held. */
export function findPantryState(pantry: PantryDetail | null, food: Food): StockState | null {
  return pickBestState((pantry?.locations ?? []).flatMap((location) => location.stock.filter((stock) => isSameStock(stock, food)).map((stock) => stock.state)))
}

export interface LowFood extends PantryFood {
  state: 'Low' | 'Out'
}

/** The foods that are low or out and not on the list: those out first, then by name. */
export function listLowFoods(pantry: PantryDetail | null, items: readonly ShoppingItemDetail[]): LowFood[] {
  const toFood = ({ foodId, name }: Food): PantryFood => ({ ...(foodId ? { id: foodId } : {}), name })
  const listed = new Set(items.map((item) => getFoodKey(toFood({ foodId: item.foodId, name: item.text }))))
  const held = new Map<string, { food: PantryFood; states: StockState[] }>()
  for (const stock of (pantry?.locations ?? []).flatMap((location) => location.stock)) {
    const food = toFood(stock)
    const key = getFoodKey(food)
    held.set(key, { food, states: [...(held.get(key)?.states ?? []), stock.state] })
  }
  const foods: LowFood[] = []
  for (const [key, { food, states }] of held) {
    const state = pickBestState(states)
    if ((state === 'Low' || state === 'Out') && !listed.has(key)) foods.push({ ...food, state })
  }
  return foods.sort((a, b) => Number(b.state === 'Out') - Number(a.state === 'Out') || a.name.localeCompare(b.name))
}
