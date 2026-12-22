import type { Fraction } from '@/api'
import { type Quantity, type Ratio, parseIngredientLine, ratio } from '@/kitchen'

export interface Amount {
  readonly lo: Ratio
  readonly hi?: Ratio
}

const mixed = ({ n, d }: Ratio) => {
  const whole = n / d
  const rest = n % d
  if (rest === 0n) return `${whole}`
  return whole === 0n ? `${rest}/${d}` : `${whole} ${rest}/${d}`
}

export const formatAmount = (amount: Amount) =>
  amount.hi ? `${mixed(amount.lo)} to ${mixed(amount.hi)}` : mixed(amount.lo)

export const amountOf = (quantity: Quantity | undefined): Amount | undefined =>
  quantity && (quantity.kind === 'exact' || quantity.kind === 'range') ? { lo: quantity.lo, hi: quantity.hi } : undefined

export type AmountReading = { ok: true; amount?: Amount } | { ok: false }

/** Reads typed amount text with the Kitchen engine, as an exact fraction or range. */
export function readAmount(text: string): AmountReading {
  if (!text.trim()) return { ok: true }
  const parsed = parseIngredientLine(`${text.trim()} x`)
  const amount = parsed.food === 'x' && !parsed.note && !parsed.quantity?.unit ? amountOf(parsed.quantity) : undefined
  return amount ? { ok: true, amount } : { ok: false }
}

const safe = (value: bigint) => (value <= BigInt(Number.MAX_SAFE_INTEGER) ? Number(value) : value.toString())

export const toFraction = ({ n, d }: Ratio): Fraction => ({ numerator: safe(n), denominator: safe(d) })

export const fromFraction = (value: Fraction): Ratio => ratio(BigInt(value.numerator), BigInt(value.denominator))
