import type { DisplayedQuantity } from './displayTypes'
import { metricMassAmount } from './metricDisplay'
import { type Quantity, convertTo, scale as scaleQuantity } from './quantity'
import { DEFAULT_TOLERANCE } from './quantityDisplay'
import type { ScaleMode } from './scaleMode'
import { displayScaled } from './scaleModeDisplay'
import { renderDisplayed } from './displayText'
import { type Ratio, ONE, compare, divide, equals, multiply } from './rational'
import { Milliliter, Ounce, Tablespoon, type UnitSystem } from './units'
import { usWeightAmount } from './usWeightDisplay'

/** The weight the API gives for a line's stored amount, in grams, with the high end of a range. */
export interface EstimatedWeight {
  readonly grams: Ratio
  readonly gramsTo?: Ratio
  /** Whose weight it is; absent is USDA's, an estimate. */
  readonly source?: 'usda' | 'household'
}

export interface WeightViewAmount {
  readonly shown: DisplayedQuantity
  readonly isEstimate: boolean
  /** True when the shown amount is the line's weight, whoever's it is; false when the line shows as the unit view shows it. */
  readonly weighed: boolean
  /** The shown text; an estimate (USDA's weight, not the household's) begins with "~". */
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
 * estimated weight, linear in the amount, is scaled and shown as a weight in those units and marked as an estimate unless it is the household's own.
 * A line with no weight shows as the unit system's view shows it, a count by its scale mode. A fixed line is weighed as written; a to-taste one reads to taste.
 */
export function weightViewAmount(
  quantity: Quantity,
  estimate: EstimatedWeight | undefined,
  scale: Ratio,
  units: UnitSystem = 'metric',
  tolerance: Ratio = DEFAULT_TOLERANCE,
  mode: ScaleMode = 'linear',
): WeightViewAmount {
  const factor = mode === 'fixed' ? ONE : scale
  if (mode === 'toTaste' && !equals(scale, ONE)) {
    const shown = displayScaled(quantity, scale, mode, units, tolerance)
    return { shown, isEstimate: false, weighed: false, text: renderDisplayed(shown) }
  }
  const scaled = scaleQuantity(quantity, factor)
  if (estimate && scaled.kind !== 'toTaste' && scaled.unit?.dimension !== 'mass' && !underATablespoon(scaled)) {
    const shown = weightShown(estimate, factor, units)
    if (shown) {
      const isEstimate = estimate.source !== 'household'
      return { shown, isEstimate, weighed: true, text: `${isEstimate ? '~' : ''}${renderDisplayed(shown)}` }
    }
  }
  const shown = displayScaled(quantity, scale, mode, units, tolerance)
  return { shown, isEstimate: false, weighed: false, text: renderDisplayed(shown) }
}
