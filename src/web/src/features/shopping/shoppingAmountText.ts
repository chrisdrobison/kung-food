import type { Fraction } from '@/api'
import { parseIngredientLine, type Rational } from '@/kitchen'

export const amountHelp = 'Enter an amount like 2, 1½ lb or 500 g.'

export interface TypedAmount {
  quantity: Fraction
  quantityTo?: Fraction
  unit?: string
}

const stand = 'shoppingfood'
const toFraction = (value: Rational): Fraction => ({ numerator: Number(value.n), denominator: Number(value.d) })

/** Reads a typed amount with the Kitchen engine's line reader. Null for anything that is not an amount above 0 and nothing else. */
export function parseShoppingAmount(text: string): TypedAmount | null {
  const { quantity, food, note } = parseIngredientLine(`${text.trim()} ${stand}`)
  if (food !== stand || note || !quantity || (quantity.kind !== 'exact' && quantity.kind !== 'range') || quantity.lo.n <= 0n) return null
  return {
    quantity: toFraction(quantity.lo),
    ...(quantity.hi ? { quantityTo: toFraction(quantity.hi) } : {}),
    ...(quantity.unit ? { unit: quantity.unit.code } : {}),
  }
}
