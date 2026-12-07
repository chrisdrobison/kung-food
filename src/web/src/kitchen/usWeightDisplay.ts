import { type DisplayAmount, measure, pinch } from './displayTypes'
import {
  type Ratio,
  ONE,
  ZERO,
  compare,
  divide,
  equals,
  floor,
  isMultipleOf,
  multiply,
  nearestMultiple,
  ratio,
  sign,
  subtract,
} from './rational'
import { Ounce, Pound } from './units'

const quarter = ratio(1n, 4n)
const half = ratio(1n, 2n)
const third = ratio(1n, 3n)
const poundOunces = ratio(16n)

/** The amount is in ounces. */
export function usWeightAmount(ounces: Ratio): DisplayAmount {
  if (sign(ounces) === 0) {
    return measure(true, { amount: ZERO, unit: Ounce })
  }
  const pounds = divide(ounces, poundOunces)
  if (isMultipleOf(pounds, quarter) || isMultipleOf(pounds, third)) {
    return measure(true, { amount: pounds, unit: Pound })
  }
  const step = compare(ounces, ONE) < 0 ? quarter : compare(ounces, poundOunces) < 0 ? half : ONE
  const rounded = nearestMultiple(ounces, step)
  if (sign(rounded) === 0) {
    return pinch()
  }
  const isExact = equals(rounded, ounces)
  const roundedPounds = divide(rounded, poundOunces)
  if (isMultipleOf(roundedPounds, quarter)) {
    return measure(isExact, { amount: roundedPounds, unit: Pound })
  }
  if (compare(rounded, poundOunces) < 0) {
    return measure(isExact, { amount: rounded, unit: Ounce })
  }
  const whole = ratio(floor(roundedPounds))
  return measure(
    isExact,
    { amount: whole, unit: Pound },
    { amount: subtract(rounded, multiply(whole, poundOunces)), unit: Ounce },
  )
}
