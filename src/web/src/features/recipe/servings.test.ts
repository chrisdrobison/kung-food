import { describe, expect, it } from 'vitest'
import { ratio } from '@/kitchen'
import { factorWords, multiplierWords } from './servings'

describe('factorWords', () => {
  it.each([
    [3n, 2n, '1½×'],
    [2n, 1n, '2×'],
    [23n, 15n, 'about 1½× (23/15)'],
    [99n, 98n, 'about 1× (99/98)'],
    [100n, 99n, 'about 1×'],
    [99n, 100n, 'about 1×'],
    [200000000n, 136077711n, 'about 1½×'],
  ])('says %s/%s as %s', (n, d, words) => {
    expect(factorWords(ratio(n, d))).toBe(words)
  })
})

describe('multiplierWords', () => {
  it.each([
    [1n, 4n, '¼×'],
    [1n, 3n, '⅓×'],
    [2n, 3n, '⅔×'],
    [3n, 4n, '¾×'],
    [1n, 1n, '1×'],
    [3n, 2n, '1½×'],
    [10n, 1n, '10×'],
  ])('says %s/%s as %s', (n, d, words) => {
    expect(multiplierWords(ratio(n, d))).toBe(words)
  })
})
