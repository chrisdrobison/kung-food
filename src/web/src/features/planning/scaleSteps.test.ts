import { describe, expect, it } from 'vitest'
import { stepScale } from './scaleSteps'

const step = (numerator: number, denominator: number, direction: 1 | -1) => {
  const next = stepScale({ numerator, denominator }, direction)
  return next && `${next.numerator}/${next.denominator}`
}

describe('cooking more or less', () => {
  it.each([
    [1, 2, '1/1'],
    [1, 1, '3/2'],
    [3, 2, '2/1'],
    [2, 1, '3/1'],
    [3, 1, '4/1'],
    [1, 3, '1/2'],
    [5, 3, '2/1'],
    [5, 2, '3/1'],
    [1000000, 1, null],
  ])('goes up from %i/%i to %s', (numerator, denominator, next) => {
    expect(step(numerator, denominator, 1)).toBe(next)
  })

  it.each([
    [4, 1, '3/1'],
    [3, 1, '2/1'],
    [2, 1, '3/2'],
    [3, 2, '1/1'],
    [1, 1, '1/2'],
    [7, 3, '2/1'],
    [4, 3, '1/1'],
    [3, 4, '1/2'],
    [1, 2, null],
    [1, 3, null],
  ])('goes down from %i/%i to %s', (numerator, denominator, next) => {
    expect(step(numerator, denominator, -1)).toBe(next)
  })
})
