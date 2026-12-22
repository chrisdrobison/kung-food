import type { Fraction, ShoppingAmountDetail, ShoppingAmountPartDetail, ShoppingItemDetail } from '@/api'
import { DEFAULT_TOLERANCE, type Quantity, type UnitSystem, displayQuantity, createExactQuantity, findUnit, createRangeQuantity, createRational, renderDisplayed } from '@/kitchen'

const toRatio = (value: Fraction) => createRational(BigInt(value.numerator), BigInt(value.denominator))

function toQuantity(part: ShoppingAmountPartDetail): Quantity | null {
  const unit = part.unit ? findUnit(part.unit) : undefined
  if (part.unit && !unit) return null
  const lo = toRatio(part.quantity)
  return part.quantityTo ? createRangeQuantity(lo, toRatio(part.quantityTo), unit) : createExactQuantity(lo, unit)
}

export interface AmountShown {
  text: string
  estimate: boolean
}

/** What an item's amount says: its parts in the member's unit system joined with " + ", or "~" and grams for an estimate. */
export function formatShownAmount(amount: ShoppingAmountDetail, system: UnitSystem): AmountShown {
  const parts = amount.parts.map(toQuantity)
  if (parts.some((part) => part === null)) return { text: '', estimate: false }
  const shown = parts.map((part) => renderDisplayed(displayQuantity(part!, amount.estimate ? 'metric' : system, DEFAULT_TOLERANCE)))
  return amount.estimate ? { text: `~${shown.join(' + ')}`, estimate: true } : { text: shown.join(' + '), estimate: false }
}

/** The recipes an item is for, each once, in the order they were added. */
export function listRecipes(item: ShoppingItemDetail): { id: string; title: string }[] {
  const seen = new Map<string, string>()
  for (const contribution of item.contributions) {
    if (contribution.recipeId && !seen.has(contribution.recipeId)) seen.set(contribution.recipeId, contribution.recipeTitle ?? '')
  }
  return [...seen].map(([id, title]) => ({ id, title }))
}

export const formatAisleTitle = (aisle: string | null | undefined) =>
  aisle ? aisle.replace(/([a-z])([A-Z])/g, '$1 $2').replace(/ And /, ' and ') : 'Other'
