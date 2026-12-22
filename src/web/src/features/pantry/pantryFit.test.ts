import { describe, expect, it } from 'vitest'
import { sortByFewestToBuy, formatFitStatus, formatFitWords, sortBySoonestExpiry, formatSimilarFoods, startsTicked, formatSuggestion, formatUseSoonStatus, formatUseSoonWords } from './pantryFit'

const fit = (missing: string[], unrecognised = 0, substituted: string[] = [], useSoon: { name: string; useBy: string }[] = []) => ({
  missing,
  substituted,
  unrecognised,
  useSoon,
})
const due = (name: string, useBy: string) => ({ name, useBy })
const today = '2026-12-16'

describe('the words for a fit', () => {
  it('say nothing to buy, or the one or two foods, or how many', () => {
    expect(formatFitWords(fit([]))).toBe('Nothing to buy')
    expect(formatFitWords(fit(['Leek']))).toBe('Buy leek')
    expect(formatFitWords(fit(['Leek', 'Rice']))).toBe('Buy leek and rice')
    expect(formatFitWords(fit(['Leek', 'Rice', 'Carrot', 'Kale', 'Pea']))).toBe('5 to buy')
  })

  it('add the lines to check, or stand alone when nothing is missing', () => {
    expect(formatFitWords(fit(['Leek'], 2))).toBe('Buy leek · 2 to check')
    expect(formatFitWords(fit(['A', 'B', 'C'], 1))).toBe('3 to buy · 1 to check')
    expect(formatFitWords(fit([], 2))).toBe('2 to check')
  })

  it('count the substitutes between what to buy and what to check', () => {
    expect(formatFitWords(fit([], 0, ['Buttermilk']))).toBe('Nothing to buy · 1 substitute')
    expect(formatFitWords(fit([], 0, ['A', 'B']))).toBe('Nothing to buy · 2 substitutes')
    expect(formatFitWords(fit(['Leek'], 0, ['A']))).toBe('Buy leek · 1 substitute')
    expect(formatFitWords(fit([], 2, ['A']))).toBe('1 substitute · 2 to check')
    expect(formatFitWords(fit(['A', 'B', 'C'], 1, ['D', 'E']))).toBe('3 to buy · 2 substitutes · 1 to check')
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

    expect(sortByFewestToBuy(recipes, (r) => fits[r])).toEqual(['zero', 'none', 'one-a', 'one-b', 'three', 'bare'])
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

    expect(sortByFewestToBuy(recipes, (r) => fits[r])).toEqual(['a', 'b', 'd', 'e', 'c'])
  })
})

describe('the status sentence', () => {
  it('counts the recipes that need nothing from the store', () => {
    expect(formatFitStatus([fit([]), fit([]), fit([]), fit(['a'])])).toBe('3 recipes need nothing from the store.')
    expect(formatFitStatus([fit([]), fit(['a'])])).toBe('1 recipe needs nothing from the store.')
  })

  it('says how many of those with nothing to buy need a substitute', () => {
    expect(formatFitStatus([fit([]), fit([], 0, ['a']), fit(['b'])])).toBe('2 recipes need nothing from the store, 1 of them with a substitute.')
    expect(formatFitStatus([fit([], 0, ['a']), fit([], 0, ['b']), fit([])])).toBe('3 recipes need nothing from the store, 2 of them with substitutes.')
    expect(formatFitStatus([fit([], 0, ['a']), fit(['b'])])).toBe('1 recipe needs nothing from the store, with a substitute.')
    expect(formatFitStatus([fit(['a'], 0, ['b'])])).toBe('Every recipe needs something from the store.')
  })

  it('says every recipe needs something when none does not, and nothing when no recipe has a fit', () => {
    expect(formatFitStatus([fit(['a']), fit([], 1)])).toBe('Every recipe needs something from the store.')
    expect(formatFitStatus([undefined])).toBe('')
    expect(formatFitStatus([])).toBe('')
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

describe('the words for food due soon', () => {
  it('name the soonest food and the weekday, today, or tomorrow', () => {
    expect(formatUseSoonWords(fit([], 0, [], [due('Yogurt', '2026-12-18')]), today)).toBe('Use yogurt by Friday')
    expect(formatUseSoonWords(fit([], 0, [], [due('Yogurt', '2026-12-16')]), today)).toBe('Use yogurt today')
    expect(formatUseSoonWords(fit([], 0, [], [due('Yogurt', '2026-12-17')]), today)).toBe('Use yogurt by tomorrow')
    expect(formatUseSoonWords(fit([], 0, [], [due('Yogurt', '2026-12-22')]), today)).toBe('Use yogurt by Tuesday')
  })

  it('count the others when there are more, naming only the soonest', () => {
    const more = [due('Yogurt', '2026-12-18'), due('Milk', '2026-12-19'), due('Kale', '2026-12-19')]
    expect(formatUseSoonWords(fit([], 0, [], more), today)).toBe('Use yogurt by Friday and 2 more soon')
    expect(formatUseSoonWords(fit([], 0, [], [due('Yogurt', '2026-12-16'), due('Milk', '2026-12-17')]), today)).toBe('Use yogurt today and 1 more soon')
  })

  it('are empty when no food is due soon', () => {
    expect(formatUseSoonWords(fit([]), today)).toBe('')
  })
})

describe('the order by food due soon', () => {
  const fits: Record<string, ReturnType<typeof fit>> = {
    A: fit(['x', 'y', 'z'], 0, [], [due('Yogurt', '2026-12-18')]),
    B: fit(['a', 'b', 'c', 'd', 'e'], 0, [], [due('Milk', '2026-12-17')]),
    C: fit(['x'], 0, [], [due('Kale', '2026-12-18'), due('Pea', '2026-12-19')]),
    D: fit([]),
  }

  it('puts the soonest date first, then more such foods, and recipes with none last', () => {
    expect(sortBySoonestExpiry(['A', 'B', 'C', 'D'], (r) => fits[r])).toEqual(['B', 'C', 'A', 'D'])
  })

  it('then fewest to buy, fewest substitutes, and the order the list had', () => {
    const tied: Record<string, ReturnType<typeof fit>> = {
      first: fit(['a'], 0, [], [due('Yogurt', '2026-12-18')]),
      few: fit([], 0, ['s'], [due('Milk', '2026-12-18')]),
      fewer: fit([], 0, [], [due('Kale', '2026-12-18')]),
      same: fit(['a'], 0, [], [due('Pea', '2026-12-18')]),
    }
    expect(sortBySoonestExpiry(['first', 'few', 'same', 'fewer'], (r) => tied[r])).toEqual(['fewer', 'few', 'first', 'same'])
  })

  it('orders recipes with no food due soon as fewest to buy does, a recipe with no fit last', () => {
    const none: Record<string, ReturnType<typeof fit>> = { many: fit(['a', 'b']), one: fit(['a']), zero: fit([]) }
    const recipes = ['many', 'bare', 'one', 'zero']
    expect(sortBySoonestExpiry(recipes, (r) => none[r])).toEqual(sortByFewestToBuy(recipes, (r) => none[r]))
    expect(sortBySoonestExpiry(recipes, (r) => none[r])).toEqual(['zero', 'one', 'many', 'bare'])
  })
})

describe('the status sentence for food due soon', () => {
  it('counts the recipes that use food due in the next 7 days', () => {
    const soon = fit([], 0, [], [due('Yogurt', '2026-12-18')])
    expect(formatUseSoonStatus([soon, soon, fit([])])).toBe('2 recipes use food due in the next 7 days.')
    expect(formatUseSoonStatus([soon, fit([])])).toBe('1 recipe uses food due in the next 7 days.')
    expect(formatUseSoonStatus([fit([]), fit(['a'])])).toBe('No recipe uses food due in the next 7 days.')
  })

  it('says nothing when no recipe has a fit', () => {
    expect(formatUseSoonStatus([undefined])).toBe('')
    expect(formatUseSoonStatus([])).toBe('')
  })
})

describe('formatSimilarFoods', () => {
  it('names one or two similar foods in lower case after "Similar:"', () => {
    expect(formatSimilarFoods(['Trout'])).toBe('Similar: trout')
    expect(formatSimilarFoods(['Trout', 'Mackerel'])).toBe('Similar: trout and mackerel')
  })

  it('says nothing when there is none', () => {
    expect(formatSimilarFoods([])).toBe('')
  })
})

describe('formatSuggestion', () => {
  it('says "Try" with the foods in lower case, then the sentence when there is one', () => {
    expect(formatSuggestion(['Yogurt'], 'The sauce will be sharper.')).toBe('Try yogurt. The sauce will be sharper.')
    expect(formatSuggestion(['Yogurt'], null)).toBe('Try yogurt.')
    expect(formatSuggestion(['Milk', 'Lemon juice'], null)).toBe('Try milk and lemon juice.')
    expect(formatSuggestion(['Milk', 'Lemon juice', 'Butter'], 'It will be richer.')).toBe('Try milk, lemon juice and butter. It will be richer.')
  })
})
