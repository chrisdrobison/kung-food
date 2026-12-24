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

/**
 * What an amount says: its parts in the member's unit system joined with " + ", or "~" and grams for an estimate. With `asTyped` each
 * part stays in its own unit's system.
 */
export function formatShownAmount(amount: ShoppingAmountDetail, system: UnitSystem, asTyped = false): AmountShown {
  const parts = amount.parts.map(toQuantity)
  if (parts.some((part) => part === null)) return { text: '', estimate: false }
  const chooseSystem = (part: Quantity) => (amount.estimate ? 'metric' : asTyped ? (part.unit?.system ?? 'us') : system)
  const shown = parts.map((part) => renderDisplayed(displayQuantity(part!, chooseSystem(part!), DEFAULT_TOLERANCE)))
  return amount.estimate ? { text: `~${shown.join(' + ')}`, estimate: true } : { text: shown.join(' + '), estimate: false }
}

/** An item's amount; one a member changed is shown in the unit it was typed in. */
export const formatItemAmount = (item: ShoppingItemDetail, system: UnitSystem) => formatShownAmount(item.amount, system, !!item.needed)

/** The recipes an item is for, each once, in the order they were added. */
export function listRecipes(item: ShoppingItemDetail): { id: string; title: string }[] {
  const seen = new Map<string, string>()
  for (const contribution of item.contributions) {
    if (contribution.recipeId && !seen.has(contribution.recipeId)) seen.set(contribution.recipeId, contribution.recipeTitle ?? '')
  }
  return [...seen].map(([id, title]) => ({ id, title }))
}
