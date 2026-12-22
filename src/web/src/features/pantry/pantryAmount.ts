import type { PantryAmount } from '@/api'
import { DEFAULT_TOLERANCE, allUnits, displayQuantity, createExactQuantity, findUnit, parseIngredientLine, createRational, ratioToString, renderDisplayed } from '@/kitchen'

export const noUnit = ''

const unitNames: Record<string, string> = { floz: 'fl oz', 'cup-us-legal': 'cup (US legal)', 'cup-metric': 'cup (metric)' }

/** "No unit" counts items; every other choice is a unit the Kitchen engine knows. */
export const unitChoices = [{ label: 'No unit', value: noUnit }, ...allUnits.map((unit) => ({ label: unitNames[unit.code] ?? unit.code, value: unit.code }))]

export const amountHelp = 'Enter a number above 0, like 2, 1.5 or 1 1/2.'

const stand = 'pantryfood'

/** Reads a typed number with the Kitchen engine's line reader. Null for anything that is not one plain number above 0. */
export function parseAmount(text: string, unit: string): PantryAmount | null {
  if (!text.trim()) return null
  const parsed = parseIngredientLine(`${text.trim()} ${stand}`)
  const quantity = parsed.quantity
  if (parsed.food !== stand || parsed.note || !quantity || quantity.kind !== 'exact' || quantity.unit || quantity.lo.n <= 0n) return null
  const known = unit === noUnit ? undefined : findUnit(unit)
  if (unit !== noUnit && !known) return null
  const fraction = { numerator: Number(quantity.lo.n), denominator: Number(quantity.lo.d) }
  return known ? { quantity: fraction, unit: known.code } : { quantity: fraction }
}

/** The text a held amount is edited from. */
export function toAmountDraft(amount: PantryAmount | null | undefined): { text: string; unit: string } {
  if (!amount?.quantity) return { text: '', unit: noUnit }
  const value = createRational(BigInt(amount.quantity.numerator), BigInt(amount.quantity.denominator))
  return { text: ratioToString(value), unit: amount.unit ?? noUnit }
}

/** An amount as the household reads it: in its own unit's system, rounded for display only. Empty when it has none. */
export function formatAmountText(amount: PantryAmount | null | undefined): string {
  if (!amount?.quantity) return ''
  const unit = amount.unit ? findUnit(amount.unit) : undefined
  if (amount.unit && !unit) return ''
  const value = createRational(BigInt(amount.quantity.numerator), BigInt(amount.quantity.denominator))
  return renderDisplayed(displayQuantity(createExactQuantity(value, unit), unit?.system ?? 'us', DEFAULT_TOLERANCE))
}
