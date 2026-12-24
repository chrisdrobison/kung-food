import { describe, expect, it } from 'vitest'
import type { PlannedMealDetail, ShoppingItemDetail } from '@/api'
import { groupByDinner } from './shoppingDinners'

const today = '2026-12-16'
const makeItem = (text: string, ...recipes: string[]): ShoppingItemDetail => ({
  id: text,
  text,
  checked: false,
  amount: { parts: [], estimate: false },
  contributions: recipes.map((title, at) => ({ id: `${text}-${at}`, lineText: text, scale: { numerator: 1, denominator: 1 }, recipeId: title, recipeTitle: title })),
})
const makeMeal = (recipeId: string, day: string, changes: Partial<PlannedMealDetail> = {}) =>
  ({ id: `${recipeId}-${day}`, recipeId, day, position: 0, kind: 'Recipe', recipeGone: false, outcome: { kind: 'None' }, ...changes }) as PlannedMealDetail

const describeGroups = (items: ShoppingItemDetail[], meals: PlannedMealDetail[] | null) => {
  const { dinners, rest } = groupByDinner(items, meals, today)
  return [
    ...dinners.map((group) => [group.title, group.day, group.things.map(({ item, also }) => [item.text, ...also].join(' + '))]),
    ...(rest.length > 0 ? [['rest', rest.map((item) => item.text)]] : []),
  ]
}

describe('the list by dinner', () => {
  it('has a thing for two dinners once, under the sooner, naming the other', () => {
    expect(describeGroups([makeItem('milk', 'Pancakes', 'Curry')], [makeMeal('Pancakes', '2026-12-17'), makeMeal('Curry', today)])).toEqual([
      ['Curry', 'Tonight', ['milk + Pancakes']],
    ])
  })

  it('orders dinners by day, then the unplanned by title, then what no recipe needs', () => {
    const items = [makeItem('salt'), makeItem('yeast', 'Waffles'), makeItem('oats', 'Porridge'), makeItem('lamb', 'Roast'), makeItem('beans', 'Chili')]

    expect(describeGroups(items, [makeMeal('Roast', '2026-12-23'), makeMeal('Chili', '2026-12-22')])).toEqual([
      ['Chili', 'Tuesday', ['beans']],
      ['Roast', 'Wed 23 Dec', ['lamb']],
      ['Porridge', 'Not planned yet', ['oats']],
      ['Waffles', 'Not planned yet', ['yeast']],
      ['rest', ['salt']],
    ])
  })

  it('does not count a meal cooked, skipped, past or of leftovers', () => {
    const meals = [
      makeMeal('Curry', '2026-12-15'),
      makeMeal('Curry', today, { outcome: { kind: 'Cooked' } }),
      makeMeal('Curry', '2026-12-17', { outcome: { kind: 'Skipped' } }),
      makeMeal('Curry', '2026-12-18', { kind: 'Leftovers' }),
    ]

    expect(describeGroups([makeItem('lime', 'Curry')], meals)).toEqual([['Curry', 'Not planned yet', ['lime']]])
  })

  it('has no days when no plan can be read', () => {
    expect(describeGroups([makeItem('lime', 'Curry'), makeItem('egg', 'Bun')], null)).toEqual([
      ['Bun', null, ['egg']],
      ['Curry', null, ['lime']],
    ])
  })
})
