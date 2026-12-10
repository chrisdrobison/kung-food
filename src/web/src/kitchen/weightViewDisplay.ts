import type { DisplayedQuantity } from './displayTypes'
import { metricMassAmount } from './metricDisplay'
import { type Quantity, convertTo, scale as scaleQuantity } from './quantity'
import { DEFAULT_TOLERANCE, displayQuantity } from './quantityDisplay'
import { renderDisplayed } from './displayText'
import { type Ratio, compare, multiply } from './rational'
import { Milliliter, Tablespoon } from './units'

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

function weightShown(estimate: EstimatedWeight, factor: Ratio): DisplayedQuantity | null {
  const low = metricMassAmount(multiply(estimate.grams, factor))
  if (low.form === 'pinch') return null
  return estimate.gramsTo
    ? { kind: 'range', low, high: metricMassAmount(multiply(estimate.gramsTo, factor)) }
    : { kind: 'exact', low, high: null }
}

/**
 * Shows an ingredient line by weight. A stated weight is shown as the metric view shows it. A volume under one US
 * tablespoon after scaling stays a volume. Otherwise an estimated weight, linear in the amount, is scaled and
 * shown as a metric weight and marked as an estimate. A line with no weight shows as the metric view shows it.
 */
export function weightViewAmount(
  quantity: Quantity,
  estimate: EstimatedWeight | undefined,
  factor: Ratio,
  tolerance: Ratio = DEFAULT_TOLERANCE,
): WeightViewAmount {
  const scaled = scaleQuantity(quantity, factor)
  if (estimate && scaled.kind !== 'toTaste' && scaled.unit?.dimension !== 'mass' && !underATablespoon(scaled)) {
    const shown = weightShown(estimate, factor)
    if (shown) return { shown, isEstimate: true, text: `~${renderDisplayed(shown)}` }
  }
  const shown = displayQuantity(scaled, 'metric', tolerance)
  return { shown, isEstimate: false, text: renderDisplayed(shown) }
}
