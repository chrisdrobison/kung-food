import type { DisplayedQuantity } from './displayTypes'
import { roundMetricMass } from './metricDisplay'
import { type Quantity, convertTo, scale as scaleQuantity } from './quantity'
import { DEFAULT_TOLERANCE } from './quantityDisplay'
import type { ScaleMode } from './scaleMode'
import { displayByScaleMode } from './scaleModeDisplay'
import { renderDisplayed } from './displayText'
import { type Rational, ONE, compare, divide, equals, multiply } from './rational'
import { Milliliter, Ounce, Tablespoon, type UnitSystem } from './units'
import { roundOunces } from './usWeightDisplay'

/** The weight the API gives for a line's stored amount, in grams, with the high end of a range. */
export interface LineWeight {
  readonly grams: Rational
  readonly gramsTo?: Rational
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

const isUnderATablespoon = (scaled: Quantity) => {
  if (scaled.unit?.dimension !== 'volume') return false
  const ml = convertTo(scaled, Milliliter)
  return compare(ml.hi ?? ml.lo, Tablespoon.toBase) < 0
}

function displayWeight(estimate: LineWeight, factor: Rational, units: UnitSystem): DisplayedQuantity | null {
  const toMassAmount = (grams: Rational) => (units === 'us' ? roundOunces(divide(grams, Ounce.toBase)) : roundMetricMass(grams))
  const low = toMassAmount(multiply(estimate.grams, factor))
  if (low.form === 'pinch') return null
  return estimate.gramsTo
    ? { kind: 'range', low, high: toMassAmount(multiply(estimate.gramsTo, factor)) }
    : { kind: 'exact', low, high: null }
}

/**
 * Shows a line by weight, in grams or ounces and pounds. An estimate is marked unless it is the household's own; a volume under one US
 * tablespoon stays a volume.
 */
export function displayWeightView(
  quantity: Quantity,
  estimate: LineWeight | undefined,
  scale: Rational,
  units: UnitSystem = 'metric',
  tolerance: Rational = DEFAULT_TOLERANCE,
  mode: ScaleMode = 'linear',
): WeightViewAmount {
  const factor = mode === 'fixed' ? ONE : scale
  if (mode === 'toTaste' && !equals(scale, ONE)) {
    const shown = displayByScaleMode(quantity, scale, mode, units, tolerance)
    return { shown, isEstimate: false, weighed: false, text: renderDisplayed(shown) }
  }
  const scaled = scaleQuantity(quantity, factor)
  if (estimate && scaled.kind !== 'toTaste' && scaled.unit?.dimension !== 'mass' && !isUnderATablespoon(scaled)) {
    const shown = displayWeight(estimate, factor, units)
    if (shown) {
      const isEstimate = estimate.source !== 'household'
      return { shown, isEstimate, weighed: true, text: `${isEstimate ? '~' : ''}${renderDisplayed(shown)}` }
    }
  }
  const shown = displayByScaleMode(quantity, scale, mode, units, tolerance)
  return { shown, isEstimate: false, weighed: false, text: renderDisplayed(shown) }
}
