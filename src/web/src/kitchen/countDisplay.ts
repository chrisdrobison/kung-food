import { type DisplayAmount, measure } from './displayTypes'
import { type Ratio, equals, nearestMultiple, ratio, sign } from './rational'

const HALF = ratio(1n, 2n)

/** Whole or half items, never zero for a nonzero amount. */
export function countAmount(count: Ratio): DisplayAmount {
  let rounded = nearestMultiple(count, HALF)
  if (sign(count) > 0 && sign(rounded) === 0) {
    rounded = HALF
  }
  return measure(equals(rounded, count), { amount: rounded })
}
