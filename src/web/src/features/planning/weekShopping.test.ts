import { describe, expect, it } from 'vitest'
import { makeMeal, makeWeekPlan } from '@/test/planFakes'
import {
  formatAddedWords,
  formatAddsWords,
  formatLeftOutWords,
  formatPutOnWords,
  listMealsToPutOn,
  listMealsToShop,
  listShoppableMeals,
} from './weekShopping'

const today = '2026-12-16'
const bread = { recipeId: 'bread', title: 'Soda bread' }
const ids = (meals: { id: string }[]) => meals.map((meal) => meal.id)

const week = makeWeekPlan([
  makeMeal('friday', '2026-12-18'),
  makeMeal('earlier', '2026-12-15'),
  makeMeal('today', today, bread),
  makeMeal('out', '2026-12-17', { kind: 'EatingOut', recipeId: null, title: null }),
  makeMeal('leftovers', '2026-12-17', { kind: 'Leftovers' }),
  makeMeal('gone', '2026-12-17', { recipeGone: true }),
  makeMeal('cooked', '2026-12-17', { outcome: { kind: 'Cooked' } }),
  makeMeal('skipped', '2026-12-17', { outcome: { kind: 'Skipped' } }),
])

describe('the dinners of a week that can be shopped for', () => {
  it('lists the recipe meals with no outcome whose recipe exists, earlier days too, in the order of the week', () => {
    expect(ids(listShoppableMeals(week))).toEqual(['earlier', 'today', 'friday'])
  })

  it('leaves out the days before today from what is to shop for', () => {
    expect(ids(listMealsToShop(week, today))).toEqual(['today', 'friday'])
  })

  it('takes every meal to shop for of a recipe when one of them is not added, and none of a recipe that is all added', () => {
    const planned = makeWeekPlan([
      makeMeal('soup1', today, { shopped: true }),
      makeMeal('soup2', '2026-12-18'),
      makeMeal('bread1', '2026-12-17', { ...bread, shopped: true }),
      makeMeal('soup-earlier', '2026-12-15'),
    ])

    expect(ids(listMealsToPutOn(planned, today))).toEqual(['soup1', 'soup2'])
  })
})

describe('the words about shopping for a week', () => {
  it('counts things', () => {
    expect(formatPutOnWords(1)).toBe('1 thing to put on the list')
    expect(formatPutOnWords(9)).toBe('9 things to put on the list')
    expect([0, 1, 2].map(formatAddsWords)).toEqual(['Adds nothing', 'Adds 1 thing', 'Adds 2 things'])
    expect(formatAddedWords(1)).toBe('1 thing is on the shopping list.')
    expect(formatAddedWords(8)).toBe('8 things are on the shopping list.')
  })

  it('names at most eight foods left out, low ones marked, then how many more', () => {
    const name = (names: string[]) => formatLeftOutWords(names.map((each) => ({ name: each, low: each === 'Rice' })))

    expect(name([])).toBe('')
    expect(name(['Rice', 'Eggs'])).toBe('Left out, in the pantry: rice (low), eggs.')
    expect(name(['A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K'])).toBe('Left out, in the pantry: a, b, c, d, e, f, g, h, and 3 more.')
  })
})
