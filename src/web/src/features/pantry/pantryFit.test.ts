import { describe, expect, it } from 'vitest'
import { fewestToBuy, fitStatus, fitWords, startsTicked } from './pantryFit'

const fit = (missing: string[], unrecognised = 0) => ({ missing, unrecognised })

describe('the words for a fit', () => {
  it('say nothing to buy, or the one or two foods, or how many', () => {
    expect(fitWords(fit([]))).toBe('Nothing to buy')
    expect(fitWords(fit(['Leek']))).toBe('Buy leek')
    expect(fitWords(fit(['Leek', 'Rice']))).toBe('Buy leek and rice')
    expect(fitWords(fit(['Leek', 'Rice', 'Carrot', 'Kale', 'Pea']))).toBe('5 to buy')
  })

  it('add the lines to check, or stand alone when nothing is missing', () => {
    expect(fitWords(fit(['Leek'], 2))).toBe('Buy leek · 2 to check')
    expect(fitWords(fit(['A', 'B', 'C'], 1))).toBe('3 to buy · 1 to check')
    expect(fitWords(fit([], 2))).toBe('2 to check')
  })
})

describe('the order by fewest to buy', () => {
  it('puts the fewest things first, keeps the order within ties and puts recipes with no fit last', () => {
    const recipes = ['three', 'none', 'one-a', 'bare', 'zero', 'one-b']
    const fits: Record<string, ReturnType<typeof fit>> = {
      three: fit(['a', 'b'], 1),
      none: fit([], 1),
      'one-a': fit(['a']),
      zero: fit([]),
      'one-b': fit([], 1),
    }

    expect(fewestToBuy(recipes, (r) => fits[r])).toEqual(['zero', 'none', 'one-a', 'one-b', 'three', 'bare'])
  })
})

describe('the status sentence', () => {
  it('counts the recipes that need nothing from the store', () => {
    expect(fitStatus([fit([]), fit([]), fit([]), fit(['a'])])).toBe('3 recipes need nothing from the store.')
    expect(fitStatus([fit([]), fit(['a'])])).toBe('1 recipe needs nothing from the store.')
  })

  it('says every recipe needs something when none does not, and nothing when no recipe has a fit', () => {
    expect(fitStatus([fit(['a']), fit([], 1)])).toBe('Every recipe needs something from the store.')
    expect(fitStatus([undefined])).toBe('')
    expect(fitStatus([])).toBe('')
  })
})

describe('the lines ticked when adding to the shopping list', () => {
  it('are all but those on hand and the staples', () => {
    expect(startsTicked('ToBuy')).toBe(true)
    expect(startsTicked('Unrecognised')).toBe(true)
    expect(startsTicked('OnHand')).toBe(false)
    expect(startsTicked('Staple')).toBe(false)
    expect(startsTicked(undefined)).toBe(true)
  })
})
