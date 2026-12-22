import type { Quantity } from './quantity'
import { type Rational, compare, divide, multiply, createRational, sign, subtract } from './rational'
import type { Unit } from './units'

const TEN_PERCENT = createRational(1n, 10n)

const multipliers: readonly Rational[] = [
  createRational(1n, 4n),
  createRational(1n, 3n),
  createRational(1n, 2n),
  createRational(2n, 3n),
  createRational(3n, 4n),
  ...Array.from({ length: 19 }, (_, i) => createRational(BigInt(i + 2), 2n)),
]

/** have over the line's amount, converted exactly; null when the line has none to set the scale or the amount cannot be compared. */
export function calculateAnchorFactor(line: Quantity, have: Rational, haveUnit?: Unit): Rational | null {
  if (line.kind === 'toTaste' || sign(line.lo) <= 0 || sign(have) <= 0) return null
  if (line.unit?.dimension !== haveUnit?.dimension) return null
  if (!line.unit || !haveUnit) return divide(have, line.lo)
  return divide(multiply(have, haveUnit.toBase), multiply(line.lo, line.unit.toBase))
}

const isCountable = (line: Quantity) => line.kind !== 'toTaste' && sign(line.lo) > 0 && line.unit?.dimension !== 'mass'

/** A weight on hand over the line's grams, for a line written as a count or a volume; null when either side cannot be compared. */
export function calculateAnchorFactorByWeight(line: Quantity, have: Rational, haveUnit: Unit, lineGrams: Rational): Rational | null {
  if (!isCountable(line) || sign(have) <= 0 || haveUnit.dimension !== 'mass' || sign(lineGrams) <= 0) return null
  return divide(multiply(have, haveUnit.toBase), lineGrams)
}

/** A weight on hand over the line's low end times the weight of one, both in one weight unit; null when either side cannot be compared. */
export function calculateAnchorFactorByEach(line: Quantity, have: Rational, each: Rational): Rational | null {
  if (!isCountable(line) || sign(have) <= 0 || sign(each) <= 0) return null
  return divide(have, multiply(line.lo, each))
}

const measureDistance = (a: Rational, b: Rational) => {
  const difference = subtract(a, b)
  return sign(difference) < 0 ? subtract(b, a) : difference
}

/** The sensible multiplier nearest the factor (the smaller of two), when it is not the factor and within 10% of it. */
export function offerAnchorMultiplier(factor: Rational): Rational | null {
  let nearest = multipliers[0]!
  for (const multiplier of multipliers) {
    if (compare(measureDistance(multiplier, factor), measureDistance(nearest, factor)) < 0) nearest = multiplier
  }
  if (compare(nearest, factor) === 0) return null
  return compare(divide(measureDistance(nearest, factor), factor), TEN_PERCENT) <= 0 ? nearest : null
}
