import { describe, expect, it } from 'vitest'
import { fewestToBuy, fitStatus, fitWords, startsTicked } from './pantryFit'

const fit = (missing: string[], unrecognised = 0, substituted: string[] = []) => ({ missing, substituted, unrecognised })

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

  it('count the substitutes between what to buy and what to check', () => {
    expect(fitWords(fit([], 0, ['Buttermilk']))).toBe('Nothing to buy · 1 substitute')
    expect(fitWords(fit([], 0, ['A', 'B']))).toBe('Nothing to buy · 2 substitutes')
    expect(fitWords(fit(['Leek'], 0, ['A']))).toBe('Buy leek · 1 substitute')
    expect(fitWords(fit([], 2, ['A']))).toBe('1 substitute · 2 to check')
    expect(fitWords(fit(['A', 'B', 'C'], 1, ['D', 'E']))).toBe('3 to buy · 2 substitutes · 1 to check')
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

  it('puts the fewest substitutes first among recipes with as much to buy', () => {
    const recipes = ['c', 'b', 'a', 'd', 'e']
    const fits: Record<string, ReturnType<typeof fit>> = {
      a: fit([]),
      b: fit([], 0, ['x']),
      c: fit(['y']),
      d: fit([], 0, ['x']),
      e: fit([], 0, ['x', 'y']),
    }

    expect(fewestToBuy(recipes, (r) => fits[r])).toEqual(['a', 'b', 'd', 'e', 'c'])
  })
})

describe('the status sentence', () => {
  it('counts the recipes that need nothing from the store', () => {
    expect(fitStatus([fit([]), fit([]), fit([]), fit(['a'])])).toBe('3 recipes need nothing from the store.')
    expect(fitStatus([fit([]), fit(['a'])])).toBe('1 recipe needs nothing from the store.')
  })

  it('says how many of those with nothing to buy need a substitute', () => {
    expect(fitStatus([fit([]), fit([], 0, ['a']), fit(['b'])])).toBe('2 recipes need nothing from the store, 1 of them with a substitute.')
    expect(fitStatus([fit([], 0, ['a']), fit([], 0, ['b']), fit([])])).toBe('3 recipes need nothing from the store, 2 of them with substitutes.')
    expect(fitStatus([fit([], 0, ['a']), fit(['b'])])).toBe('1 recipe needs nothing from the store, with a substitute.')
    expect(fitStatus([fit(['a'], 0, ['b'])])).toBe('Every recipe needs something from the store.')
  })

  it('says every recipe needs something when none does not, and nothing when no recipe has a fit', () => {
    expect(fitStatus([fit(['a']), fit([], 1)])).toBe('Every recipe needs something from the store.')
    expect(fitStatus([undefined])).toBe('')
    expect(fitStatus([])).toBe('')
  })
})

describe('the lines ticked when adding to the shopping list', () => {
  it('are all but those on hand, with a substitute, and the staples', () => {
    expect(startsTicked('ToBuy')).toBe(true)
    expect(startsTicked('Unrecognised')).toBe(true)
    expect(startsTicked('OnHand')).toBe(false)
    expect(startsTicked('Staple')).toBe(false)
    expect(startsTicked('Substitute')).toBe(false)
    expect(startsTicked(undefined)).toBe(true)
  })
})
