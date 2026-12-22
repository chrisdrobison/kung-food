import type { FoundFoodDetail, PantryLocationDetail, PantryStockDetail } from '@/api'

export interface AddOption {
  food: FoundFoodDetail
  note?: string
  action: 'Add' | 'Restock' | 'Already here'
  /** The food's stock in the chosen location, when it is there. */
  stock?: PantryStockDetail
}

/** What each food found offers, given what the chosen location and the others hold. */
export function buildAddOptions(foods: readonly FoundFoodDetail[], locations: readonly PantryLocationDetail[], chosenId: string): AddOption[] {
  const chosen = locations.find((location) => location.id === chosenId)
  return foods.map((food) => {
    const stock = chosen?.stock.find((held) => held.foodId === food.id)
    if (stock) return stock.state === 'Have' ? { food, stock, note: 'Have', action: 'Already here' } : { food, stock, note: stock.state, action: 'Restock' }
    const elsewhere = locations.find((location) => location.stock.some((held) => held.foodId === food.id))
    return { food, note: elsewhere ? `In ${elsewhere.name}` : (food.matchedName ?? undefined), action: 'Add' }
  })
}

/** Where the food named exactly by the text is, or -1. */
export const findExactOption = (options: readonly AddOption[]) => options.findIndex((option) => option.food.exact)
