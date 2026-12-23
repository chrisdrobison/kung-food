import type { FoundFoodDetail, PantryLocationDetail, PantryStockDetail, StockState } from '@/api'
import { canNameItem, normalizeItemName } from './pantryFoods'

export interface AddOption {
  key: string
  name: string
  /** The catalogue food, when the row is one. */
  foodId?: string
  note?: string
  action: 'Add' | 'Restock' | 'Already here'
  /** The row's stock in the chosen location, when it is there. */
  stock?: PantryStockDetail
  /** The text names this row as a whole. */
  exact: boolean
  /** The row for the typed words themselves. */
  typed?: boolean
}

const describeHeld = (stock: PantryStockDetail): { note: StockState; action: 'Restock' | 'Already here' } => ({
  note: stock.state,
  action: stock.state === 'Have' ? 'Already here' : 'Restock',
})

/** Builds what a row offers, given its stock in the chosen location and the others that hold it. */
function buildHeldParts(
  isSame: (stock: PantryStockDetail) => boolean,
  locations: readonly PantryLocationDetail[],
  chosenId: string,
  otherName?: string,
): Pick<AddOption, 'stock' | 'note' | 'action'> {
  const stock = locations.find((location) => location.id === chosenId)?.stock.find(isSame)
  if (stock) return { stock, ...describeHeld(stock) }
  const elsewhere = locations.find((location) => location.stock.some(isSame))
  return { note: elsewhere ? `In ${elsewhere.name}` : otherName, action: 'Add' }
}

/**
 * The rows for the text: the foods found, the own items of the pantry that hold it, then the words themselves unless a row is exactly them.
 * Without the answer for the text as it is now, the foods of the earlier one only.
 */
export function buildAddOptions(
  foods: readonly FoundFoodDetail[],
  text: string | null,
  locations: readonly PantryLocationDetail[],
  chosenId: string,
): AddOption[] {
  const options: AddOption[] = foods.map((food) => ({
    key: food.id,
    name: food.name,
    foodId: food.id,
    exact: food.exact,
    ...buildHeldParts((held) => held.foodId === food.id, locations, chosenId, food.matchedName ?? undefined),
  }))
  if (text === null) return options

  const wanted = normalizeItemName(text)
  const own = new Map(
    locations
      .flatMap((location) => location.stock)
      .filter((stock) => !stock.foodId && normalizeItemName(stock.name).includes(wanted))
      .map((stock) => [normalizeItemName(stock.name), stock.name]),
  )
  for (const [key, name] of own) {
    const parts = buildHeldParts((held) => !held.foodId && normalizeItemName(held.name) === key, locations, chosenId)
    options.push({ key: `own:${key}`, name, exact: key === wanted && !!parts.stock, ...parts })
  }

  if (canNameItem(text) && !options.some((option) => option.exact))
    options.push({ key: 'typed', name: text.trim(), action: 'Add', note: 'Your own item', exact: false, typed: true })
  return options
}

/** Where Enter starts: the exact food, else the own item of that name here, else the typed words; -1 when there is none of these. */
export function findStartOption(options: readonly AddOption[]) {
  const exact = options.findIndex((option) => option.exact)
  return exact >= 0 ? exact : options.findIndex((option) => option.typed)
}
