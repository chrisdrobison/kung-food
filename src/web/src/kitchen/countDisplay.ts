import { type DisplayAmount, buildDisplayAmount } from './displayTypes'
import { type Rational, equals, roundToNearest, createRational, sign } from './rational'

const HALF = createRational(1n, 2n)

/** Whole or half items, never zero for a nonzero amount. */
export function roundCount(count: Rational): DisplayAmount {
  let rounded = roundToNearest(count, HALF)
  if (sign(count) > 0 && sign(rounded) === 0) {
    rounded = HALF
  }
  return buildDisplayAmount(equals(rounded, count), { amount: rounded })
}
