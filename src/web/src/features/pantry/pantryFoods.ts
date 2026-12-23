/** A catalogue food, or an own item when there is no id: then its name is what it is. */
export interface PantryFood {
  id?: string
  name: string
  /** Starts unticked in the list of foods to put in. */
  unticked?: boolean
}

export const normalizeItemName = (name: string) => name.trim().replace(/\s+/g, ' ').toLowerCase()

/** Whether the words can name an item: the server wants a letter or a digit outside parentheses. */
export const canNameItem = (name: string) => /[\p{L}\p{N}]/u.test(name.replace(/\([^)]*\)/g, ''))

/** A food id is a slug, so it never clashes with an own item's key. */
export const getFoodKey = (food: PantryFood) => food.id ?? `own:${normalizeItemName(food.name)}`

/** Whether two stocks are the same food or the same words. The server also matches plurals and accents, and refuses those itself. */
export const isSameStock = (one: { foodId?: string | null; name: string }, other: { foodId?: string | null; name: string }) =>
  one.foodId || other.foodId ? one.foodId === other.foodId : normalizeItemName(one.name) === normalizeItemName(other.name)
