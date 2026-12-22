import type { Fraction } from '@/api'
import { type Quantity, type Rational, parseIngredientLine, createRational } from '@/kitchen'

export interface Amount {
  readonly lo: Rational
  readonly hi?: Rational
}

const toMixedNumber = ({ n, d }: Rational) => {
  const whole = n / d
  const rest = n % d
  if (rest === 0n) return `${whole}`
  return whole === 0n ? `${rest}/${d}` : `${whole} ${rest}/${d}`
}

export const formatAmount = (amount: Amount) =>
  amount.hi ? `${toMixedNumber(amount.lo)} to ${toMixedNumber(amount.hi)}` : toMixedNumber(amount.lo)

export const toAmount = (quantity: Quantity | undefined): Amount | undefined =>
  quantity && (quantity.kind === 'exact' || quantity.kind === 'range') ? { lo: quantity.lo, hi: quantity.hi } : undefined

export type AmountReading = { ok: true; amount?: Amount } | { ok: false }

/** Reads typed amount text with the Kitchen engine, as an exact fraction or range. */
export function readAmountText(text: string): AmountReading {
  if (!text.trim()) return { ok: true }
  const parsed = parseIngredientLine(`${text.trim()} x`)
  const amount = parsed.food === 'x' && !parsed.note && !parsed.quantity?.unit ? toAmount(parsed.quantity) : undefined
  return amount ? { ok: true, amount } : { ok: false }
}

const toSafeNumber = (value: bigint) => (value <= BigInt(Number.MAX_SAFE_INTEGER) ? Number(value) : value.toString())

export const toFraction = ({ n, d }: Rational): Fraction => ({ numerator: toSafeNumber(n), denominator: toSafeNumber(d) })

export const fromFraction = (value: Fraction): Rational => createRational(BigInt(value.numerator), BigInt(value.denominator))
