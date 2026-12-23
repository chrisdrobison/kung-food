import type { ShoppingItemDetail } from '@/api'
import { canNameItem, getFoodKey, type PantryFood } from '@/features/pantry/pantryFoods'

const itemNameMaxLength = 100

/** The checked items the pantry can be offered: each food once, then each other text once as an own item, and how many texts are too long. */
export function listCheckedForPantry(items: ShoppingItemDetail[]) {
  const foods = new Map<string, PantryFood>()
  const own = new Map<string, PantryFood>()
  let tooLong = 0
  for (const item of items) {
    if (!item.checked) continue
    if (item.foodId) {
      if (!foods.has(item.foodId)) foods.set(item.foodId, { id: item.foodId, name: item.text })
      continue
    }
    const food = { name: item.text.trim().replace(/\s+/g, ' ') }
    if (food.name.length > itemNameMaxLength) tooLong += 1
    else if (canNameItem(food.name) && !own.has(getFoodKey(food))) own.set(getFoodKey(food), food)
  }
  return { foods: [...foods.values(), ...own.values()], tooLong }
}
