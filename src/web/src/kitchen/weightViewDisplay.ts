import type { DisplayedQuantity } from './displayTypes'
import { metricMassAmount } from './metricDisplay'
import { type Quantity, convertTo, scale as scaleQuantity } from './quantity'
import { DEFAULT_TOLERANCE } from './quantityDisplay'
import type { ScaleMode } from './scaleMode'
import { displayScaled } from './scaleModeDisplay'
import { renderDisplayed } from './displayText'
import { type Ratio, compare, divide, multiply } from './rational'
import { Milliliter, Ounce, Tablespoon, type UnitSystem } from './units'
import { usWeightAmount } from './usWeightDisplay'

/** The weight the API gives for a line's stored amount, in grams, with the high end of a range. */
export interface EstimatedWeight {
  readonly grams: Ratio
  readonly gramsTo?: Ratio
}

export interface WeightViewAmount {
  readonly shown: DisplayedQuantity
  readonly isEstimate: boolean
  /** The shown text; an estimate begins with "~". */
  readonly text: string
}

const underATablespoon = (scaled: Quantity) => {
  if (scaled.unit?.dimension !== 'volume') return false
  const ml = convertTo(scaled, Milliliter)
  return compare(ml.hi ?? ml.lo, Tablespoon.toBase) < 0
}

function weightShown(estimate: EstimatedWeight, factor: Ratio, units: UnitSystem): DisplayedQuantity | null {
  const mass = (grams: Ratio) => (units === 'us' ? usWeightAmount(divide(grams, Ounce.toBase)) : metricMassAmount(grams))
  const low = mass(multiply(estimate.grams, factor))
  if (low.form === 'pinch') return null
  return estimate.gramsTo
    ? { kind: 'range', low, high: mass(multiply(estimate.gramsTo, factor)) }
    : { kind: 'exact', low, high: null }
}

/**
 * Shows an ingredient line by weight, in grams (`metric`) or ounces and pounds (`us`). A stated weight is shown as
 * that unit system's view shows it. A volume under one US tablespoon after scaling stays a volume. Otherwise an
 * estimated weight, linear in the amount, is scaled and shown as a weight in those units and marked as an estimate.
 * A line with no weight shows as the unit system's view shows it, a count by its scale mode.
 */
export function weightViewAmount(
  quantity: Quantity,
  estimate: EstimatedWeight | undefined,
  factor: Ratio,
  units: UnitSystem = 'metric',
  tolerance: Ratio = DEFAULT_TOLERANCE,
  mode: ScaleMode = 'linear',
): WeightViewAmount {
  const scaled = scaleQuantity(quantity, factor)
  if (estimate && scaled.kind !== 'toTaste' && scaled.unit?.dimension !== 'mass' && !underATablespoon(scaled)) {
    const shown = weightShown(estimate, factor, units)
    if (shown) return { shown, isEstimate: true, text: `~${renderDisplayed(shown)}` }
  }
  const shown = displayScaled(quantity, factor, mode, units, tolerance)
  return { shown, isEstimate: false, text: renderDisplayed(shown) }
}
