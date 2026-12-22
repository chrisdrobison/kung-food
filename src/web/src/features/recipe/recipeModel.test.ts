import { describe, expect, it } from 'vitest'
import { isScale } from './recipeModel'

describe('isScale', () => {
  it.each(['1', '2', '1/2', '23/15', '999999999', '1000000000/136077711', `${'1'.repeat(30)}/${'9'.repeat(30)}`])('accepts %s', (value) => {
    expect(isScale(value)).toBe(true)
  })

  it.each(['0', '01', '1/0', '1/', '/2', '1.5', '-1', '', 1, null, '1'.repeat(31), `1/${'1'.repeat(31)}`])('refuses %s', (value) => {
    expect(isScale(value)).toBe(false)
  })
})
