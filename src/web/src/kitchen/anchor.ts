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

const countable = (line: Quantity) => line.kind !== 'toTaste' && sign(line.lo) > 0 && line.unit?.dimension !== 'mass'

/** A weight on hand over the line's grams, for a line written as a count or a volume; null when either side cannot be compared. */
export function anchorFactorByWeight(line: Quantity, have: Ratio, haveUnit: Unit, lineGrams: Ratio): Ratio | null {
  if (!countable(line) || sign(have) <= 0 || haveUnit.dimension !== 'mass' || sign(lineGrams) <= 0) return null
  return divide(multiply(have, haveUnit.toBase), lineGrams)
}

/** A weight on hand over the line's low end times the weight of one, both in one weight unit; null when either side cannot be compared. */
export function anchorFactorByEach(line: Quantity, have: Ratio, each: Ratio): Ratio | null {
  if (!countable(line) || sign(have) <= 0 || sign(each) <= 0) return null
  return divide(have, multiply(line.lo, each))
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
