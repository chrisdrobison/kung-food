import type { ShoppingItemDetail } from '@/api'
import { canNameItem, getFoodKey, type PantryFood } from '@/features/pantry/pantryFoods'

const itemNameMaxLength = 100

/** The item as the pantry can hold it: its food, else its words as an own item; null for words that cannot name one. */
export function toPantryFood(item: ShoppingItemDetail): PantryFood | null {
  if (item.foodId) return { id: item.foodId, name: item.text }
  const name = item.text.trim().replace(/\s+/g, ' ')
  return name.length <= itemNameMaxLength && canNameItem(name) ? { name } : null
}

/** The checked items the pantry can be offered: each food once, then each other text once as an own item, and how many texts are too long. */
export function listCheckedForPantry(items: ShoppingItemDetail[]) {
  const foods = new Map<string, PantryFood>()
  const own = new Map<string, PantryFood>()
  let tooLong = 0
  for (const item of items) {
    if (!item.checked) continue
    const food = toPantryFood(item)
    if (food?.id) {
      if (!foods.has(food.id)) foods.set(food.id, food)
    } else if (food) {
      if (!own.has(getFoodKey(food))) own.set(getFoodKey(food), food)
    } else if (item.text.trim().replace(/\s+/g, ' ').length > itemNameMaxLength) tooLong += 1
  }
  return { foods: [...foods.values(), ...own.values()], tooLong }
}
