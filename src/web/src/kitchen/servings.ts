import { roundCount } from './countDisplay'
import { renderDisplayed } from './displayText'
import { type Rational, divide, multiply, sign } from './rational'

export interface ScaledYield {
  readonly amount: Rational
  readonly amountTo?: Rational
}

/** The factor that turns the base yield amount into the wanted one. Refuses a base or a wanted amount of zero or less. */
export function calculateServingsFactor(baseAmount: Rational, wanted: Rational): Rational {
  if (sign(baseAmount) <= 0 || sign(wanted) <= 0) {
    throw new RangeError('Servings must be above zero.')
  }
  return divide(wanted, baseAmount)
}

/** The amount, and the high end of a range, times the factor. Refuses a factor of zero or less. */
export function scaleYield(amount: Rational, amountTo: Rational | undefined, factor: Rational): ScaledYield {
  if (sign(factor) <= 0) {
    throw new RangeError('A yield factor must be above zero.')
  }
  return { amount: multiply(amount, factor), amountTo: amountTo && multiply(amountTo, factor) }
}

/** The yield as shown, rounded as a count is: to the nearest half, never zero for a nonzero amount. */
export function formatYield(yieldAmount: ScaledYield): string {
  const low = roundCount(yieldAmount.amount)
  return renderDisplayed({
    kind: yieldAmount.amountTo ? 'range' : 'exact',
    low,
    high: yieldAmount.amountTo ? roundCount(yieldAmount.amountTo) : null,
  })
}
