import { type DisplayAmount, buildDisplayAmount, buildPinchAmount } from './displayTypes'
import {
  type Rational,
  ONE,
  ZERO,
  compare,
  divide,
  equals,
  floor,
  isMultipleOf,
  multiply,
  roundToNearest,
  createRational,
  sign,
  subtract,
} from './rational'
import { Ounce, Pound } from './units'

const quarter = createRational(1n, 4n)
const half = createRational(1n, 2n)
const third = createRational(1n, 3n)
const poundOunces = createRational(16n)

/** The amount is in ounces. */
export function roundOunces(ounces: Rational): DisplayAmount {
  if (sign(ounces) === 0) {
    return buildDisplayAmount(true, { amount: ZERO, unit: Ounce })
  }
  const pounds = divide(ounces, poundOunces)
  if (isMultipleOf(pounds, quarter) || isMultipleOf(pounds, third)) {
    return buildDisplayAmount(true, { amount: pounds, unit: Pound })
  }
  const step = compare(ounces, ONE) < 0 ? quarter : compare(ounces, poundOunces) < 0 ? half : ONE
  const rounded = roundToNearest(ounces, step)
  if (sign(rounded) === 0) {
    return buildPinchAmount()
  }
  const isExact = equals(rounded, ounces)
  const roundedPounds = divide(rounded, poundOunces)
  if (isMultipleOf(roundedPounds, quarter)) {
    return buildDisplayAmount(isExact, { amount: roundedPounds, unit: Pound })
  }
  if (compare(rounded, poundOunces) < 0) {
    return buildDisplayAmount(isExact, { amount: rounded, unit: Ounce })
  }
  const whole = createRational(floor(roundedPounds))
  return buildDisplayAmount(
    isExact,
    { amount: whole, unit: Pound },
    { amount: subtract(rounded, multiply(whole, poundOunces)), unit: Ounce },
  )
}
