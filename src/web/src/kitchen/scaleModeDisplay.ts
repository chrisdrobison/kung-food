import type { DisplayAmount, DisplayedQuantity } from './displayTypes'
import { type Quantity, scale as scaleQuantity } from './quantity'
import { DEFAULT_TOLERANCE, displayQuantity } from './quantityDisplay'
import { type Ratio, ONE, compare, equals, floor, isInteger, ratio, sign } from './rational'
import type { ScaleMode } from './scaleMode'
import type { UnitSystem } from './units'

const whole = (amount: Ratio): DisplayAmount => ({ form: 'measure', terms: [{ amount }], isExact: true })

/** A discrete count that scales to a fraction shows the whole numbers around it: low is at least 1, high rounds up. */
export function discreteShown(scaled: Quantity, factor: Ratio, mode: ScaleMode): DisplayedQuantity | null {
  const highEnd = scaled.hi ?? scaled.lo
  if (
    mode !== 'discrete' ||
    equals(factor, ONE) ||
    scaled.unit !== undefined ||
    scaled.kind === 'toTaste' ||
    (isInteger(scaled.lo) && isInteger(highEnd))
  ) {
    return null
  }
  const lowFloor = ratio(floor(scaled.lo))
  const low = isInteger(scaled.lo) ? scaled.lo : compare(lowFloor, ONE) < 0 ? ONE : lowFloor
  const high = isInteger(highEnd) ? highEnd : ratio(floor(highEnd) + 1n)
  return equals(low, high)
    ? { kind: 'exact', low: whole(low), high: null }
    : { kind: 'range', low: whole(low), high: whole(high) }
}

/** Shows a scaled line by its scale mode. A sublinear amount shows as a linear one, a fixed one as written and a to-taste one as to taste. */
export function displayScaled(
  quantity: Quantity,
  factor: Ratio,
  mode: ScaleMode,
  view: UnitSystem,
  tolerance: Ratio = DEFAULT_TOLERANCE,
): DisplayedQuantity {
  if (!equals(factor, ONE)) {
    if (mode === 'toTaste') return { kind: 'toTaste', low: null, high: null }
    if (mode === 'fixed') return displayQuantity(quantity, view, tolerance)
  }
  const scaled = scaleQuantity(quantity, factor)
  return discreteShown(scaled, factor, mode) ?? displayQuantity(scaled, view, tolerance)
}

/** True for a sublinear line with an amount above zero that is scaled up. */
export const tasteAndAdjust = (quantity: Quantity, factor: Ratio, mode: ScaleMode): boolean =>
  mode === 'sublinear' && compare(factor, ONE) > 0 && quantity.kind !== 'toTaste' && sign(quantity.hi ?? quantity.lo) > 0

/** True for a fixed line with an amount above zero that is scaled: it is shown as written. */
export const notScaled = (quantity: Quantity, factor: Ratio, mode: ScaleMode): boolean =>
  mode === 'fixed' && !equals(factor, ONE) && quantity.kind !== 'toTaste' && sign(quantity.hi ?? quantity.lo) > 0
