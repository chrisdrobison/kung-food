import { roundCount } from './countDisplay'
import type { DisplayAmount, DisplayedQuantity } from './displayTypes'
import { roundMetricMass, roundMetricVolume } from './metricDisplay'
import { type Quantity, convertTo } from './quantity'
import { type Rational, createRational, sign } from './rational'
import { Gram, Milliliter, Ounce, Teaspoon, type UnitSystem } from './units'
import { displayUsVolume } from './usVolumeDisplay'
import { roundOunces } from './usWeightDisplay'

export const DEFAULT_TOLERANCE = createRational(1n, 20n)
export const STRICT_TOLERANCE = createRational(3n, 100n)

function displayRangeEnds(quantity: Quantity, display: (amount: Rational) => DisplayAmount): DisplayedQuantity {
  return {
    kind: quantity.kind,
    low: display(quantity.lo),
    high: quantity.hi ? display(quantity.hi) : null,
  }
}

/**
 * Shows a quantity in a unit system view: converts within its dimension, then rounds for display.
 * The tolerance applies to US volumes and to metric volumes under a tablespoon. Volume is never converted to weight here.
 */
export function displayQuantity(
  quantity: Quantity,
  view: UnitSystem,
  tolerance: Rational = DEFAULT_TOLERANCE,
): DisplayedQuantity {
  if (sign(tolerance) < 0) {
    throw new RangeError('The tolerance cannot be negative.')
  }
  if (quantity.kind === 'toTaste') {
    return { kind: 'toTaste', low: null, high: null }
  }
  const dimension = quantity.unit?.dimension
  if (dimension === undefined) {
    return displayRangeEnds(quantity, roundCount)
  }
  if (dimension === 'volume') {
    return view === 'us'
      ? displayRangeEnds(convertTo(quantity, Teaspoon), (amount) => displayUsVolume(amount, tolerance))
      : displayRangeEnds(convertTo(quantity, Milliliter), (amount) => roundMetricVolume(amount, tolerance))
  }
  return view === 'us'
    ? displayRangeEnds(convertTo(quantity, Ounce), roundOunces)
    : displayRangeEnds(convertTo(quantity, Gram), roundMetricMass)
}
