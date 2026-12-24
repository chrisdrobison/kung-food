import type { ShoppingItemDetail } from '@/api'
import { isSameStock } from '@/features/pantry/pantryFoods'
import type { usePantry } from '@/features/pantry/usePantry'
import { toPantryFood } from './checkedForPantry'
import { lastPlace } from './lastPlace'

export interface Had {
  /** What to say once the item is off the list. */
  words: string
}

/** Has the pantry hold the item's food as Have. Null when the pantry could not, and the item then stays on the list. */
export async function stockAsHad(item: ShoppingItemDetail, pantry: ReturnType<typeof usePantry>): Promise<Had | null> {
  const offTheList = { words: `${item.text} is off the list.` }
  const food = toPantryFood(item)
  if (!food) return offTheList
  await pantry.load()
  if (!pantry.pantry.value) return null
  const locations = pantry.pantry.value.locations
  const wanted = { foodId: food.id, name: food.name }
  const held = locations.flatMap((location) => location.stock.filter((stock) => isSameStock(stock, wanted)))
  if (held.length > 0) {
    for (const stock of held.filter((each) => each.state !== 'Have')) {
      if (!(await pantry.setState(stock.id, 'Have'))) return null
    }
    return { words: `${item.text} is Have in the pantry.` }
  }
  const place = locations.find((location) => location.id === lastPlace.value) ?? locations[0]
  if (!place) return offTheList
  if (!(await pantry.stockFoods([food.id ? { foodId: food.id, locationId: place.id } : { name: food.name, locationId: place.id }]))) return null
  lastPlace.value = place.id
  return { words: `${item.text} is in the pantry: ${place.name}.` }
}
