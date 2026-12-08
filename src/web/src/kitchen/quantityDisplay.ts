import { countAmount } from './countDisplay'
import type { DisplayAmount, DisplayedQuantity } from './displayTypes'
import { metricMassAmount, metricVolumeAmount } from './metricDisplay'
import { type Quantity, convertTo } from './quantity'
import { type Ratio, ratio, sign } from './rational'
import { Gram, Milliliter, Ounce, Teaspoon, type UnitSystem } from './units'
import { usVolumeEnd } from './usVolumeDisplay'
import { usWeightAmount } from './usWeightDisplay'

export const DEFAULT_TOLERANCE = ratio(1n, 20n)
export const STRICT_TOLERANCE = ratio(3n, 100n)

function ends(quantity: Quantity, display: (amount: Ratio) => DisplayAmount): DisplayedQuantity {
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
  tolerance: Ratio = DEFAULT_TOLERANCE,
): DisplayedQuantity {
  if (sign(tolerance) < 0) {
    throw new RangeError('The tolerance cannot be negative.')
  }
  if (quantity.kind === 'toTaste') {
    return { kind: 'toTaste', low: null, high: null }
  }
  const dimension = quantity.unit?.dimension
  if (dimension === undefined) {
    return ends(quantity, countAmount)
  }
  if (dimension === 'volume') {
    return view === 'us'
      ? ends(convertTo(quantity, Teaspoon), (amount) => usVolumeEnd(amount, tolerance))
      : ends(convertTo(quantity, Milliliter), (amount) => metricVolumeAmount(amount, tolerance))
  }
  return view === 'us'
    ? ends(convertTo(quantity, Ounce), usWeightAmount)
    : ends(convertTo(quantity, Gram), metricMassAmount)
}
