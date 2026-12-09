import { countAmount } from './countDisplay'
import { renderDisplayed } from './displayText'
import { type Ratio, divide, multiply, sign } from './rational'

export interface ScaledYield {
  readonly amount: Ratio
  readonly amountTo?: Ratio
}

/** The factor that turns the base yield amount into the wanted one. Refuses a base or a wanted amount of zero or less. */
export function servingsFactor(baseAmount: Ratio, wanted: Ratio): Ratio {
  if (sign(baseAmount) <= 0 || sign(wanted) <= 0) {
    throw new RangeError('Servings must be above zero.')
  }
  return divide(wanted, baseAmount)
}

/** The amount, and the high end of a range, times the factor. Refuses a factor of zero or less. */
export function scaleYield(amount: Ratio, amountTo: Ratio | undefined, factor: Ratio): ScaledYield {
  if (sign(factor) <= 0) {
    throw new RangeError('A yield factor must be above zero.')
  }
  return { amount: multiply(amount, factor), amountTo: amountTo && multiply(amountTo, factor) }
}

/** The yield as shown, rounded as a count is: to the nearest half, never zero for a nonzero amount. */
export function yieldText(yieldAmount: ScaledYield): string {
  const low = countAmount(yieldAmount.amount)
  return renderDisplayed({
    kind: yieldAmount.amountTo ? 'range' : 'exact',
    low,
    high: yieldAmount.amountTo ? countAmount(yieldAmount.amountTo) : null,
  })
}
