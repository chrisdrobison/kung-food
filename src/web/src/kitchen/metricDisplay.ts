import { type DisplayAmount, buildDisplayAmount, buildPinchAmount } from './displayTypes'
import { type Rational, ZERO, compare, divide, equals, roundToNearest, createRational, sign } from './rational'
import { Gram, Kilogram, Liter, Milliliter, Tablespoon, Teaspoon, type Unit } from './units'
import { roundTeaspoons } from './usVolumeDisplay'

interface Band {
  readonly upTo: Rational
  readonly step: Rational
}

const createBands = (...pairs: [bigint, bigint][]): Band[] => pairs.map(([upTo, step]) => ({ upTo: createRational(upTo), step: createRational(step) }))

const volumeBands = createBands([30n, 1n], [100n, 5n], [250n, 10n])
const massBands = createBands([10n, 1n], [100n, 5n], [500n, 10n])
const lastStep = createRational(25n)
const thousand = createRational(1000n)

function roundMetric(amount: Rational, table: Band[], small: Unit, large: Unit): DisplayAmount {
  if (sign(amount) === 0) {
    return buildDisplayAmount(true, { amount: ZERO, unit: small })
  }
  const step = table.find((b) => compare(amount, b.upTo) <= 0)?.step ?? lastStep
  const rounded = roundToNearest(amount, step)
  if (sign(rounded) === 0) {
    return buildPinchAmount()
  }
  const unit = compare(rounded, thousand) >= 0 ? large : small
  return buildDisplayAmount(equals(rounded, amount), { amount: divide(rounded, unit.toBase), unit })
}

/** The amount is in mL. Under a US tablespoon it is shown in teaspoons. */
export const roundMetricVolume = (milliliters: Rational, tolerance: Rational) =>
  sign(milliliters) > 0 && compare(milliliters, Tablespoon.toBase) < 0
    ? roundTeaspoons(divide(milliliters, Teaspoon.toBase), tolerance)
    : roundMetric(milliliters, volumeBands, Milliliter, Liter)

/** The amount is in g. */
export const roundMetricMass = (grams: Rational) => roundMetric(grams, massBands, Gram, Kilogram)
