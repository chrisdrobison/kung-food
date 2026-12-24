import { describe, expect, it } from 'vitest'
import { parseShoppingAmount } from './shoppingAmountText'

const whole = (numerator: number, denominator = 1) => ({ numerator, denominator })

describe('a typed amount', () => {
  it.each([
    ['2', { quantity: whole(2) }],
    [' 1½ lb ', { quantity: whole(3, 2), unit: 'lb' }],
    ['500 g', { quantity: whole(500), unit: 'g' }],
    ['2-3', { quantity: whole(2), quantityTo: whole(3) }],
    ['1 to 2 cups', { quantity: whole(1), quantityTo: whole(2), unit: 'cup' }],
  ])('reads %s', (text, amount) => {
    expect(parseShoppingAmount(text)).toEqual(amount)
  })

  it.each(['', 'lots', '0', '3-2', '2 cans', '500 g flour', '1 cup + 2 tbsp', 'salt to taste'])('does not read "%s"', (text) => {
    expect(parseShoppingAmount(text)).toBeNull()
  })
})
