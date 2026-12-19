import { type Quantity, type Ratio, anchorFactor, anchorFactorByEach, anchorFactorByWeight, anchorOffer, compare, exact, findUnit, ratio, weightViewAmount } from '@/kitchen'
import type { Ingredient, IngredientGroup } from './recipeView'

const MOST = ratio(100n)
const LEAST = ratio(1n, 100n)

const weightUnits = ['oz', 'lb', 'g', 'kg']
const volumeUnits = ['tsp', 'tbsp', 'cup', 'floz', 'ml', 'l']
const labels: Record<string, string> = { '': 'count', floz: 'fl oz', ml: 'mL', l: 'L', pt: 'pt', qt: 'qt', gal: 'gal', 'cup-us-legal': 'US legal cup', 'cup-metric': 'metric cup' }

/** Whether a factor is within 100 times and a hundredth of the recipe. */
export const withinLimits = (factor: Ratio) => compare(factor, MOST) <= 0 && compare(factor, LEAST) >= 0

/** The lines that can set the scale: those with an amount above zero, in recipe order. */
export const anchorLines = (groups: IngredientGroup[]): Ingredient[] =>
  groups.flatMap((group) => group.ingredients).filter(({ quantity }) => quantity && quantity.kind !== 'toTaste' && quantity.lo.n > 0n)

/** The units an amount on hand can be in for a line: a weight is always one, and a count starts with none. */
export function unitChoices(quantity: Quantity): { label: string; value: string }[] {
  const unit = quantity.unit
  const codes = !unit ? ['', ...weightUnits] : unit.dimension === 'mass' ? weightUnits : [...(volumeUnits.includes(unit.code) ? volumeUnits : [...volumeUnits, unit.code]), ...weightUnits]
  return codes.map((code) => ({ label: labels[code] ?? code, value: code }))
}

const isWeightUnit = (code: string) => findUnit(code)?.dimension === 'mass'

/** How a weight on hand reaches a line written as a count or a volume: the line's own weight, or what one of it weighs, asked for. */
export type WeightBridge = { kind: 'none' } | { kind: 'weight'; grams: Ratio; text: string; estimate: boolean } | { kind: 'each'; per: string }

export function weightBridge(line: Ingredient, unitCode: string): WeightBridge {
  const quantity = line.quantity
  if (!quantity || quantity.unit?.dimension === 'mass' || !isWeightUnit(unitCode)) return { kind: 'none' }
  if (line.weight) {
    const shown = weightViewAmount(exact(ratio(1n)), { grams: line.weight.grams, source: line.weight.source }, ratio(1n), findUnit(unitCode)!.system === 'us' ? 'us' : 'metric')
    if (shown.weighed) return { kind: 'weight', grams: line.weight.grams, text: shown.text, estimate: shown.isEstimate }
  }
  return { kind: 'each', per: quantity.unit ? `1 ${labels[quantity.unit.code] ?? quantity.unit.code}` : '' }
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
  | { kind: 'invalidEach' }
  | { kind: 'outOfRange' }
  | { kind: 'ready'; factor: Ratio; offer: Ratio | null }

/** What an amount on hand makes of a line: nothing typed yet, an amount that does not read, a factor past 100 times or a hundredth, or the factor and the multiplier to offer. */
export function anchorResult(line: Ingredient, amountText: string, unitCode: string, eachText = ''): AnchorResult {
  const quantity = line.quantity!
  if (amountText.trim() === '') return { kind: 'idle' }
  const have = readAmount(amountText)
  const bridge = weightBridge(line, unitCode)
  let factor: Ratio | null = null
  if (bridge.kind === 'none') factor = have && anchorFactor(quantity, have, quantity.unit && (findUnit(unitCode) ?? quantity.unit))
  else if (bridge.kind === 'weight') factor = have && anchorFactorByWeight(quantity, have, findUnit(unitCode)!, bridge.grams)
  else if (have) {
    if (eachText.trim() === '') return { kind: 'idle' }
    const each = readAmount(eachText)
    if (!each) return { kind: 'invalidEach' }
    factor = anchorFactorByEach(quantity, have, each)
  }
  if (!factor) return { kind: 'invalid' }
  if (!withinLimits(factor)) return { kind: 'outOfRange' }
  return { kind: 'ready', factor, offer: anchorOffer(factor) }
}
