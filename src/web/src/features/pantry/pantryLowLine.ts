import type { PantryDetail, ShoppingListDetail } from '@/api'
import { listLowFoods } from '@/features/shopping/lowFoods'

export interface LowLine {
  /** "4 items", which the line sets apart. */
  count: string
  /** The words after the count. */
  rest: string
  /** The words of the button that adds what is not on the list; null when there is nothing it could add. */
  button: string | null
  /** The names the button adds. */
  add: string[]
}

function describeListed(total: number, listed: number) {
  if (listed === 0) return ''
  if (total === 1) return ', and it is on your list'
  if (listed === total) return ', and all are on your list'
  return `, and ${listed} ${listed === 1 ? 'is' : 'are'} on your list`
}

/** The line about what is low or out, or null when nothing is. With no list it has the count only. */
export function describeLowLine(pantry: PantryDetail, list: ShoppingListDetail | null): LowLine | null {
  const total = listLowFoods(pantry, []).length
  if (total === 0) return null
  const missing = list ? listLowFoods(pantry, list.aisles.flatMap((group) => group.items)) : null
  const add = (missing ?? []).map((food) => food.name)
  const only = add.length === 1 ? add[0]!.toLowerCase() : null
  return {
    count: total === 1 ? '1 item' : `${total} items`,
    rest: ` ${total === 1 ? 'is' : 'are'} low or out${describeListed(total, missing ? total - missing.length : 0)}.`,
    button: add.length === 0 ? null : `Add ${only ?? add.length} to shopping`,
    add,
  }
}
