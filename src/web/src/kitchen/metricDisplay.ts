import { type DisplayAmount, measure, pinch } from './displayTypes'
import { type Ratio, ZERO, compare, divide, equals, nearestMultiple, ratio, sign } from './rational'
import { Gram, Kilogram, Liter, Milliliter, Tablespoon, Teaspoon, type Unit } from './units'
import { teaspoonsOnlyAmount } from './usVolumeDisplay'

interface Band {
  readonly upTo: Ratio
  readonly step: Ratio
}

const bands = (...pairs: [bigint, bigint][]): Band[] => pairs.map(([upTo, step]) => ({ upTo: ratio(upTo), step: ratio(step) }))

const volumeBands = bands([30n, 1n], [100n, 5n], [250n, 10n])
const massBands = bands([10n, 1n], [100n, 5n], [500n, 10n])
const lastStep = ratio(25n)
const thousand = ratio(1000n)

function roundMetric(amount: Ratio, table: Band[], small: Unit, large: Unit): DisplayAmount {
  if (sign(amount) === 0) {
    return measure(true, { amount: ZERO, unit: small })
  }
  const step = table.find((b) => compare(amount, b.upTo) <= 0)?.step ?? lastStep
  const rounded = nearestMultiple(amount, step)
  if (sign(rounded) === 0) {
    return pinch()
  }
  const unit = compare(rounded, thousand) >= 0 ? large : small
  return measure(equals(rounded, amount), { amount: divide(rounded, unit.toBase), unit })
}

/** The amount is in mL. Under a US tablespoon it is shown in teaspoons. */
export const metricVolumeAmount = (milliliters: Ratio, tolerance: Ratio) =>
  sign(milliliters) > 0 && compare(milliliters, Tablespoon.toBase) < 0
    ? teaspoonsOnlyAmount(divide(milliliters, Teaspoon.toBase), tolerance)
    : roundMetric(milliliters, volumeBands, Milliliter, Liter)

/** The amount is in g. */
export const metricMassAmount = (grams: Ratio) => roundMetric(grams, massBands, Gram, Kilogram)
