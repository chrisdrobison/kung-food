import { type Quantity, type Ratio, anchorFactor, anchorOffer, compare, findUnit, ratio } from '@/kitchen'
import type { Ingredient, IngredientGroup } from './recipeView'

const MOST = ratio(100n)
const LEAST = ratio(1n, 100n)

const weightUnits = ['oz', 'lb', 'g', 'kg']
const volumeUnits = ['tsp', 'tbsp', 'cup', 'floz', 'ml', 'l']
const labels: Record<string, string> = { floz: 'fl oz', ml: 'mL', l: 'L', pt: 'pt', qt: 'qt', gal: 'gal', 'cup-us-legal': 'US legal cup', 'cup-metric': 'metric cup' }

/** The lines that can set the scale: those with an amount above zero, in recipe order. */
export const anchorLines = (groups: IngredientGroup[]): Ingredient[] =>
  groups.flatMap((group) => group.ingredients).filter(({ quantity }) => quantity && quantity.kind !== 'toTaste' && quantity.lo.n > 0n)

/** The units an amount on hand can be in for a line: its dimension's, starting with none for a count. */
export function unitChoices(quantity: Quantity): { label: string; value: string }[] {
  const unit = quantity.unit
  if (!unit) return []
  const codes = unit.dimension === 'mass' ? weightUnits : volumeUnits
  return (codes.includes(unit.code) ? codes : [...codes, unit.code]).map((code) => ({ label: labels[code] ?? code, value: code }))
}

/** An amount typed as a whole number, a decimal of up to three places, a fraction or a mixed number, above zero; null for anything else. */
export function readAmount(text: string): Ratio | null {
  const value = text.trim()
  const decimal = /^(\d{0,9})\.(\d{1,3})$|^(\d{1,9})$/.exec(value)
  if (decimal) {
    const places = decimal[2] ?? ''
    const amount = ratio(BigInt(`${decimal[1] ?? decimal[3] ?? ''}${places}` || '0'), 10n ** BigInt(places.length))
    return amount.n > 0n ? amount : null
  }
  const fraction = /^(?:(\d{1,9})\s+)?(\d{1,9})\/(\d{1,9})$/.exec(value)
  if (!fraction) return null
  const [whole, top, bottom] = [BigInt(fraction[1] ?? 0), BigInt(fraction[2]!), BigInt(fraction[3]!)]
  if (bottom === 0n) return null
  const amount = ratio(whole * bottom + top, bottom)
  return amount.n > 0n ? amount : null
}

export type AnchorResult =
  | { kind: 'idle' }
  | { kind: 'invalid' }
  | { kind: 'outOfRange' }
  | { kind: 'ready'; factor: Ratio; offer: Ratio | null }

/** What an amount on hand makes of a line: nothing typed yet, an amount that does not read, a factor past 100 times or a hundredth, or the factor and the multiplier to offer. */
export function anchorResult(quantity: Quantity, amountText: string, unitCode: string): AnchorResult {
  if (amountText.trim() === '') return { kind: 'idle' }
  const have = readAmount(amountText)
  const factor = have && anchorFactor(quantity, have, quantity.unit && (findUnit(unitCode) ?? quantity.unit))
  if (!factor) return { kind: 'invalid' }
  if (compare(factor, MOST) > 0 || compare(factor, LEAST) < 0) return { kind: 'outOfRange' }
  return { kind: 'ready', factor, offer: anchorOffer(factor) }
}
