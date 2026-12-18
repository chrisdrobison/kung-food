import type { Quantity } from './quantity'
import { type Ratio, compare, divide, multiply, ratio, sign, subtract } from './rational'
import type { Unit } from './units'

const TEN_PERCENT = ratio(1n, 10n)

const multipliers: readonly Ratio[] = [
  ratio(1n, 4n),
  ratio(1n, 3n),
  ratio(1n, 2n),
  ratio(2n, 3n),
  ratio(3n, 4n),
  ...Array.from({ length: 19 }, (_, i) => ratio(BigInt(i + 2), 2n)),
]

/** have over the line's amount, converted exactly; null when the line has none to set the scale or the amount cannot be compared. */
export function anchorFactor(line: Quantity, have: Ratio, haveUnit?: Unit): Ratio | null {
  if (line.kind === 'toTaste' || sign(line.lo) <= 0 || sign(have) <= 0) return null
  if (line.unit?.dimension !== haveUnit?.dimension) return null
  if (!line.unit || !haveUnit) return divide(have, line.lo)
  return divide(multiply(have, haveUnit.toBase), multiply(line.lo, line.unit.toBase))
}

const distance = (a: Ratio, b: Ratio) => {
  const difference = subtract(a, b)
  return sign(difference) < 0 ? subtract(b, a) : difference
}

/** The sensible multiplier nearest the factor (the smaller of two), when it is not the factor and within 10% of it. */
export function anchorOffer(factor: Ratio): Ratio | null {
  let nearest = multipliers[0]!
  for (const multiplier of multipliers) {
    if (compare(distance(multiplier, factor), distance(nearest, factor)) < 0) nearest = multiplier
  }
  if (compare(nearest, factor) === 0) return null
  return compare(divide(distance(nearest, factor), factor), TEN_PERCENT) <= 0 ? nearest : null
}
