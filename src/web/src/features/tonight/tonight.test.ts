import { describe, expect, it } from 'vitest'
import type { PantryDetail, PlannedMealDetail, RecipePantryFitDetail, ShoppingListDetail } from '@/api'
import {
  chooseDinner,
  countToBuy,
  describeEaters,
  describePantryFit,
  findMealToAsk,
  listNextDays,
  listOtherMeals,
  listShortWarnings,
  listUseSoon,
  listWeeksToRead,
} from './tonight'

// 2026-12-18 is a Friday.
const today = '2026-12-18'

const makeMeal = (id: string, day: string, over: Partial<PlannedMealDetail> = {}): PlannedMealDetail => ({
  id,
  day,
  position: 0,
  kind: 'Recipe',
  recipeGone: false,
  scale: { numerator: 1, denominator: 1 },
  eaterIds: ['s', 'r'],
  everyone: false,
  foodConflicts: [],
  outcome: { kind: 'None' },
  recipeId: id,
  title: id,
  ...over,
})
const cooked = { kind: 'Cooked' as const, entryId: 'e', cookedOn: today, verdicts: [] }

describe('the weeks to read', () => {
  it('are those of a week ago, today and five days on, each once', () => {
    expect(listWeeksToRead('2026-12-18')).toEqual(['2026-12-07', '2026-12-14', '2026-12-21'])
    expect(listWeeksToRead('2026-12-14')).toEqual(['2026-12-07', '2026-12-14'])
  })
})

describe("tonight's meal", () => {
  const out = makeMeal('out', today, { kind: 'EatingOut', recipeId: null, position: 0 })
  const left = makeMeal('left', today, { kind: 'Leftovers', position: 1 })
  const done = makeMeal('done', today, { outcome: cooked, position: 2 })
  const open = makeMeal('open', today, { position: 3 })

  it('is the first recipe with no answer, then leftovers, then eating out, then the last meal', () => {
    expect(chooseDinner([out, left, done, open])?.id).toBe('open')
    expect(chooseDinner([out, left, done])?.id).toBe('left')
    expect(chooseDinner([done, out])?.id).toBe('out')
    expect(chooseDinner([done, makeMeal('skipped', today, { outcome: { kind: 'Skipped' }, position: 4 })])?.id).toBe('skipped')
    expect(chooseDinner([])).toBeUndefined()
  })

  it('does not offer a deleted recipe to cook before one that is there', () => {
    expect(chooseDinner([makeMeal('gone', today, { recipeGone: true }), open])?.id).toBe('open')
  })

  it('leaves the day’s other meals in their order', () => {
    expect(listOtherMeals([open, done, out], open).map((meal) => meal.id)).toEqual(['out', 'done'])
  })
})

describe('the next five days', () => {
  it('are the five days from tomorrow, across the end of the week, each with its dinner and how many more', () => {
    const days = listNextDays(today, [
      makeMeal('sat-out', '2026-12-19', { kind: 'EatingOut', recipeId: null }),
      makeMeal('sat', '2026-12-19', { position: 1 }),
      makeMeal('wed', '2026-12-23'),
      makeMeal('thu', '2026-12-24'),
    ])

    expect(days.map((d) => [d.day, d.meal?.id, d.more])).toEqual([
      ['2026-12-19', 'sat', 1],
      ['2026-12-20', undefined, 0],
      ['2026-12-21', undefined, 0],
      ['2026-12-22', undefined, 0],
      ['2026-12-23', 'wed', 0],
    ])
  })
})

describe('the meal to ask about', () => {
  it('is the newest recipe of the last 7 days before today that nobody answered', () => {
    const meals = [
      makeMeal('seven', '2026-12-11'),
      makeMeal('newer', '2026-12-16'),
      makeMeal('newest-first', '2026-12-17'),
      makeMeal('newest', '2026-12-17', { position: 1 }),
      makeMeal('tonight', today),
      makeMeal('answered', '2026-12-17', { position: 2, outcome: cooked }),
      makeMeal('skipped', '2026-12-17', { position: 3, outcome: { kind: 'Skipped' } }),
      makeMeal('left', '2026-12-17', { position: 4, kind: 'Leftovers' }),
      makeMeal('gone', '2026-12-17', { position: 5, recipeGone: true }),
    ]

    expect(findMealToAsk(meals, today)?.id).toBe('newest')
    expect(findMealToAsk([meals[0]!], today)?.id).toBe('seven')
  })

  it('is not one from 8 days ago', () => {
    expect(findMealToAsk([makeMeal('old', '2026-12-10')], today)).toBeUndefined()
  })
})

describe('who is eating', () => {
  const eaters = [
    { id: 's', name: 'Sam' },
    { id: 'r', name: 'Robin' },
    { id: 'c', name: 'Casey' },
  ]

  it('is said in words', () => {
    const say = (eaterIds: string[], everyone = false) => describeEaters(makeMeal('m', today, { eaterIds, everyone }), eaters)
    expect(say(['s', 'r', 'c'], true)).toBe('Everyone is eating')
    expect(say(['s', 'r'])).toBe('Sam and Robin are eating')
    expect(say(['s'])).toBe('Only Sam is eating')
    expect(say([])).toBeNull()
  })

  it('is not said for a household of one', () => {
    expect(describeEaters(makeMeal('m', today, { eaterIds: ['s'], everyone: true }), [eaters[0]!])).toBeNull()
  })
})

const makeFit = (over: Partial<RecipePantryFitDetail> & { fits?: string[] } = {}): RecipePantryFitDetail => ({
  stocked: true,
  missing: [],
  substituted: [],
  unrecognised: 0,
  useSoon: [],
  lines: (over.fits ?? ['OnHand', 'Staple']).map((fit, at) => ({ lineId: `${at}`, fit: fit as 'OnHand', substitute: null, similar: [], low: false })),
  ...over,
})

describe("the pantry's words", () => {
  it('count what is on hand or a staple and name what is still to buy', () => {
    const words = describePantryFit(makeFit({ fits: ['OnHand', 'Staple', 'ToBuy', 'ToBuy'], missing: ['Lemongrass', 'Small eggplants'] }))
    expect(words).toEqual({ lead: 'You have 2 of 4 ingredients.', toBuy: ['lemongrass', 'small eggplants'], more: 0, rest: [] })
  })

  it('name at most three and say how many more', () => {
    const words = describePantryFit(makeFit({ fits: ['ToBuy'], missing: ['A', 'B', 'C', 'D', 'E'] }))
    expect([words?.toBuy, words?.more]).toEqual([['a', 'b', 'c'], 2])
  })

  it('add what is to check and what has a substitute', () => {
    const words = describePantryFit(makeFit({ fits: ['OnHand', 'Unrecognised', 'Substitute'], unrecognised: 1, substituted: ['Yogurt'] }))
    expect(words?.rest).toEqual(['1 to check.', '1 substitute.'])
  })

  it('say everything is there when all is on hand', () => {
    expect(describePantryFit(makeFit())).toEqual({ lead: 'You have everything.', toBuy: [], more: 0, rest: [] })
  })

  it('are not there when the pantry holds nothing or was not read', () => {
    expect(describePantryFit(makeFit({ stocked: false }))).toBeNull()
    expect(describePantryFit(null)).toBeNull()
  })
})

const stock = (name: string, useBy: string | null, state: 'Have' | 'Low' | 'Out' = 'Have') => ({ id: name, name, state, useBy })
const pantry = (...stocks: ReturnType<typeof stock>[]): PantryDetail => ({ version: 1, locations: [{ id: 'l', name: 'Fridge', stock: stocks }] })

describe('foods to use soon', () => {
  it('are at most three that are not out and due in the next 7 days, today counted, or past, soonest first, with how many more', () => {
    const soon = listUseSoon(
      pantry(
        stock('Shrimp', '2026-12-24'),
        stock('Yogurt', '2026-12-19', 'Low'),
        stock('Cilantro', today),
        stock('Cream', '2026-12-16'),
        stock('Milk', '2026-12-25'),
        stock('Ham', today, 'Out'),
        stock('Rice', null),
      ),
      today,
    )

    expect(soon.foods.map((f) => [f.name, f.words, f.rowWords, f.tone])).toEqual([
      ['Cream', 'Was 16 Dec', 'Was 16 Dec', 'bad'],
      ['Cilantro', 'Today', 'Use today', 'bad'],
      ['Yogurt', 'Tomorrow', 'Use tomorrow', 'caution'],
    ])
    expect(soon.foods[0]!.location).toBe('fridge')
    expect(soon.more).toBe(1)
  })

  it('name the weekday further out', () => {
    expect(listUseSoon(pantry(stock('Shrimp', '2026-12-24')), today).foods[0]).toMatchObject({ words: 'Thursday', rowWords: 'Use Thursday', tone: 'muted' })
  })
})

const list = (...aisles: [string | null, boolean[]][]): ShoppingListDetail => ({
  version: 1,
  aisles: aisles.map(([aisle, ticks]) => ({
    aisle,
    items: ticks.map((checked, at) => ({ id: `${aisle}${at}`, text: 't', checked, amount: { parts: [], estimate: false }, contributions: [] })),
  })),
})

describe('items to buy by type', () => {
  it('counts the unticked of each type', () => {
    expect(countToBuy(list(['Produce', [false, false, true]], ['DairyAndEggs', [false]], ['Bakery', [true]]))).toEqual({
      total: 3,
      types: [
        { name: 'Produce', count: 2 },
        { name: 'Dairy and Eggs', count: 1 },
      ],
    })
  })

  it('keeps two types and puts the rest together when there are more than three', () => {
    const counted = countToBuy(list(['Produce', [false, false, false]], ['DairyAndEggs', [false, false]], ['Bakery', [false]], ['Frozen', [false, false]], [null, [false, false, false]]))
    expect(counted.total).toBe(11)
    expect(counted.types.map((type) => [type.name, type.count])).toEqual([
      ['Produce', 3],
      ['Dairy and Eggs', 2],
      ['Everything else', 6],
    ])
  })
})

describe('short food warnings', () => {
  it('are one line for each eater, allergies first', () => {
    const conflict = (eaterName: string, foodName: string, kind: 'Allergy' | 'Avoids') => ({ eaterId: eaterName, eaterName, food: foodName, foodName, kind, lineIds: [] })
    expect(listShortWarnings([conflict('Robin', 'Olives', 'Avoids'), conflict('Casey', 'Sesame', 'Allergy'), conflict('Casey', 'Peanut', 'Allergy')])).toEqual([
      { key: 'Allergy:Casey', allergy: true, text: 'Casey: peanut, sesame' },
      { key: 'Avoids:Robin', allergy: false, text: 'Robin: olives' },
    ])
  })
})
