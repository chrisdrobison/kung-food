import { describe, expect, it } from 'vitest'
import { sortByFewestToBuy, formatFitStatus, formatFitWords, formatNotInHouse, sortBySoonestExpiry, formatSimilarFoods, startsTicked, formatSuggestion, formatUseSoonStatus, formatUseSoonWords } from './pantryFit'

const makeFit = (missing: string[], unrecognised = 0, substituted: string[] = [], useSoon: { name: string; useBy: string }[] = []) => ({
  missing,
  substituted,
  unrecognised,
  useSoon,
})
const makeDue = (name: string, useBy: string) => ({ name, useBy })
const today = '2026-12-16'

describe('the words for a fit', () => {
  it('say nothing to buy, or the one or two foods, or how many', () => {
    expect(formatFitWords(makeFit([]))).toBe('Nothing to buy')
    expect(formatFitWords(makeFit(['Leek']))).toBe('Buy leek')
    expect(formatFitWords(makeFit(['Leek', 'Rice']))).toBe('Buy leek and rice')
    expect(formatFitWords(makeFit(['Leek', 'Rice', 'Carrot', 'Kale', 'Pea']))).toBe('5 to buy')
  })

  it('add the lines to check, or stand alone when nothing is missing', () => {
    expect(formatFitWords(makeFit(['Leek'], 2))).toBe('Buy leek · 2 to check')
    expect(formatFitWords(makeFit(['A', 'B', 'C'], 1))).toBe('3 to buy · 1 to check')
    expect(formatFitWords(makeFit([], 2))).toBe('2 to check')
  })

  it('count the substitutes between what to buy and what to check', () => {
    expect(formatFitWords(makeFit([], 0, ['Buttermilk']))).toBe('Nothing to buy · 1 substitute')
    expect(formatFitWords(makeFit([], 0, ['A', 'B']))).toBe('Nothing to buy · 2 substitutes')
    expect(formatFitWords(makeFit(['Leek'], 0, ['A']))).toBe('Buy leek · 1 substitute')
    expect(formatFitWords(makeFit([], 2, ['A']))).toBe('1 substitute · 2 to check')
    expect(formatFitWords(makeFit(['A', 'B', 'C'], 1, ['D', 'E']))).toBe('3 to buy · 2 substitutes · 1 to check')
  })
})

describe('the order by fewest to buy', () => {
  it('puts the fewest things first, keeps the order within ties and puts recipes with no fit last', () => {
    const recipes = ['three', 'none', 'one-a', 'bare', 'zero', 'one-b']
    const fits: Record<string, ReturnType<typeof makeFit>> = {
      three: makeFit(['a', 'b'], 1),
      none: makeFit([], 1),
      'one-a': makeFit(['a']),
      zero: makeFit([]),
      'one-b': makeFit([], 1),
    }

    expect(sortByFewestToBuy(recipes, (r) => fits[r])).toEqual(['zero', 'none', 'one-a', 'one-b', 'three', 'bare'])
  })

  it('puts the fewest substitutes first among recipes with as much to buy', () => {
    const recipes = ['c', 'b', 'a', 'd', 'e']
    const fits: Record<string, ReturnType<typeof makeFit>> = {
      a: makeFit([]),
      b: makeFit([], 0, ['x']),
      c: makeFit(['y']),
      d: makeFit([], 0, ['x']),
      e: makeFit([], 0, ['x', 'y']),
    }

    expect(sortByFewestToBuy(recipes, (r) => fits[r])).toEqual(['a', 'b', 'd', 'e', 'c'])
  })
})

describe('the status sentence', () => {
  it('counts the recipes that need nothing from the store', () => {
    expect(formatFitStatus([makeFit([]), makeFit([]), makeFit([]), makeFit(['a'])])).toBe('3 recipes need nothing from the store.')
    expect(formatFitStatus([makeFit([]), makeFit(['a'])])).toBe('1 recipe needs nothing from the store.')
  })

  it('says how many of those with nothing to buy need a substitute', () => {
    expect(formatFitStatus([makeFit([]), makeFit([], 0, ['a']), makeFit(['b'])])).toBe('2 recipes need nothing from the store, 1 of them with a substitute.')
    expect(formatFitStatus([makeFit([], 0, ['a']), makeFit([], 0, ['b']), makeFit([])])).toBe('3 recipes need nothing from the store, 2 of them with substitutes.')
    expect(formatFitStatus([makeFit([], 0, ['a']), makeFit(['b'])])).toBe('1 recipe needs nothing from the store, with a substitute.')
    expect(formatFitStatus([makeFit(['a'], 0, ['b'])])).toBe('Every recipe needs something from the store.')
  })

  it('says every recipe needs something when none does not, and nothing when no recipe has a fit', () => {
    expect(formatFitStatus([makeFit(['a']), makeFit([], 1)])).toBe('Every recipe needs something from the store.')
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
    expect(formatUseSoonWords(makeFit([], 0, [], [makeDue('Yogurt', '2026-12-18')]), today)).toBe('Use yogurt by Friday')
    expect(formatUseSoonWords(makeFit([], 0, [], [makeDue('Yogurt', '2026-12-16')]), today)).toBe('Use yogurt today')
    expect(formatUseSoonWords(makeFit([], 0, [], [makeDue('Yogurt', '2026-12-17')]), today)).toBe('Use yogurt by tomorrow')
    expect(formatUseSoonWords(makeFit([], 0, [], [makeDue('Yogurt', '2026-12-22')]), today)).toBe('Use yogurt by Tuesday')
  })

  it('count the others when there are more, naming only the soonest', () => {
    const more = [makeDue('Yogurt', '2026-12-18'), makeDue('Milk', '2026-12-19'), makeDue('Kale', '2026-12-19')]
    expect(formatUseSoonWords(makeFit([], 0, [], more), today)).toBe('Use yogurt by Friday and 2 more soon')
    expect(formatUseSoonWords(makeFit([], 0, [], [makeDue('Yogurt', '2026-12-16'), makeDue('Milk', '2026-12-17')]), today)).toBe('Use yogurt today and 1 more soon')
  })

  it('are empty when no food is due soon', () => {
    expect(formatUseSoonWords(makeFit([]), today)).toBe('')
  })
})

describe('the order by food due soon', () => {
  const fits: Record<string, ReturnType<typeof makeFit>> = {
    A: makeFit(['x', 'y', 'z'], 0, [], [makeDue('Yogurt', '2026-12-18')]),
    B: makeFit(['a', 'b', 'c', 'd', 'e'], 0, [], [makeDue('Milk', '2026-12-17')]),
    C: makeFit(['x'], 0, [], [makeDue('Kale', '2026-12-18'), makeDue('Pea', '2026-12-19')]),
    D: makeFit([]),
  }

  it('puts the soonest date first, then more such foods, and recipes with none last', () => {
    expect(sortBySoonestExpiry(['A', 'B', 'C', 'D'], (r) => fits[r])).toEqual(['B', 'C', 'A', 'D'])
  })

  it('then fewest to buy, fewest substitutes, and the order the list had', () => {
    const tied: Record<string, ReturnType<typeof makeFit>> = {
      first: makeFit(['a'], 0, [], [makeDue('Yogurt', '2026-12-18')]),
      few: makeFit([], 0, ['s'], [makeDue('Milk', '2026-12-18')]),
      fewer: makeFit([], 0, [], [makeDue('Kale', '2026-12-18')]),
      same: makeFit(['a'], 0, [], [makeDue('Pea', '2026-12-18')]),
    }
    expect(sortBySoonestExpiry(['first', 'few', 'same', 'fewer'], (r) => tied[r])).toEqual(['fewer', 'few', 'first', 'same'])
  })

  it('orders recipes with no food due soon as fewest to buy does, a recipe with no fit last', () => {
    const none: Record<string, ReturnType<typeof makeFit>> = { many: makeFit(['a', 'b']), one: makeFit(['a']), zero: makeFit([]) }
    const recipes = ['many', 'bare', 'one', 'zero']
    expect(sortBySoonestExpiry(recipes, (r) => none[r])).toEqual(sortByFewestToBuy(recipes, (r) => none[r]))
    expect(sortBySoonestExpiry(recipes, (r) => none[r])).toEqual(['zero', 'one', 'many', 'bare'])
  })
})

describe('the status sentence for food due soon', () => {
  it('counts the recipes that use food due in the next 7 days', () => {
    const soon = makeFit([], 0, [], [makeDue('Yogurt', '2026-12-18')])
    expect(formatUseSoonStatus([soon, soon, makeFit([])])).toBe('2 recipes use food due in the next 7 days.')
    expect(formatUseSoonStatus([soon, makeFit([])])).toBe('1 recipe uses food due in the next 7 days.')
    expect(formatUseSoonStatus([makeFit([]), makeFit(['a'])])).toBe('No recipe uses food due in the next 7 days.')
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

describe('what is not in the house', () => {
  it.each([
    [[], ''],
    [['Lemongrass'], 'Not in the house: lemongrass.'],
    [['Lemongrass', 'Eggplant'], 'Not in the house: lemongrass and eggplant.'],
    [['Rice', 'Basil', 'Lime'], 'Not in the house: rice, basil and lime.'],
    [['Rice', 'Basil', 'Lime', 'Chilli', 'Sugar'], 'Not in the house: rice, basil, lime and 2 more.'],
  ])('names %j', (missing, words) => {
    expect(formatNotInHouse(missing)).toBe(words)
  })
})
