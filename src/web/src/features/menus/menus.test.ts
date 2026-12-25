import { describe, expect, it } from 'vitest'
import type { MenuDetail, MenuListItem, MenuTimelineEntryDetail } from '@/api'
import { describeDishMakes, describeMenuFacts, formatMenuWhen, formatPastDay, groupTimelineByDay, listCardDishes, listUnplacedDishes, splitMenus } from './menus'

const makeSummary = (name: string, date: string, serveTime = '17:00'): MenuListItem => ({ id: name, name, date, serveTime, dishes: [] })
const makeEntry = (at: string, kind: MenuTimelineEntryDetail['kind'], title?: string, dishId?: string): MenuTimelineEntryDetail => ({ at, kind, title, dishId })
const makeScale = (numerator: number, denominator = 1) => ({ numerator, denominator })

describe('splitMenus', () => {
  it('puts a menu on or after today in coming up, soonest first, and older ones in past, newest first', () => {
    const { comingUp, past } = splitMenus(
      [
        makeSummary('last year', '2025-12-25'),
        makeSummary('new year', '2026-12-31'),
        makeSummary('today late', '2026-12-20', '19:00'),
        makeSummary('today early', '2026-12-20', '12:00'),
        makeSummary('long ago', '2024-12-25'),
        makeSummary('yesterday', '2026-12-19'),
      ],
      '2026-12-20',
    )

    expect(comingUp.map((menu) => menu.name)).toEqual(['today early', 'today late', 'new year'])
    expect(past.map((menu) => menu.name)).toEqual(['yesterday', 'last year', 'long ago'])
  })

  it('has nothing past when every menu is coming up', () => {
    expect(splitMenus([makeSummary('a', '2026-12-25')], '2026-12-20').past).toEqual([])
  })
})

describe('the words of a menu', () => {
  it('writes the day, with the year when it is not this year', () => {
    expect(formatMenuWhen('2026-12-31', '19:00', '2026-12-20')).toBe('Thursday 31 December, 7:00 pm')
    expect(formatMenuWhen('2027-01-09', '12:30', '2026-12-20')).toBe('Saturday 9 January 2027, 12:30 pm')
    expect(formatPastDay('2026-11-26', '2026-12-20')).toBe('Thu 26 Nov')
    expect(formatPastDay('2025-11-27', '2026-12-20')).toBe('Thu 27 Nov 2025')
  })

  it('says who it is for and when the first dish is begun', () => {
    expect(describeMenuFacts(8, '2026-12-31T15:00:00', '2026-12-31')).toBe('For 8 · first start 3:00 pm')
    expect(describeMenuFacts(undefined, '2026-12-31T15:00:00', '2026-12-31')).toBe('First start 3:00 pm')
    expect(describeMenuFacts(8, undefined, '2026-12-31')).toBe('For 8')
    expect(describeMenuFacts(undefined, undefined, '2026-12-31')).toBeNull()
    expect(describeMenuFacts(8, '2026-12-30T19:00:00', '2026-12-31')).toBe('For 8 · first start Wed 30 Dec, 7:00 pm')
  })

  it('names six dishes, and five and how many more beyond that', () => {
    const titles = ['a', 'b', 'c', 'd', 'e', 'f', 'g', 'h']

    expect(listCardDishes(titles.slice(0, 6))).toEqual(titles.slice(0, 6))
    expect(listCardDishes(titles)).toEqual(['a', 'b', 'c', 'd', 'e', 'and 3 more'])
  })

  it.each([
    [makeScale(2), { amount: makeScale(4), unit: 'servings' }, 'Serves 8'],
    [makeScale(2), { amount: makeScale(4), amountTo: makeScale(6), unit: null }, 'Serves 8 to 12'],
    [makeScale(1), { amount: makeScale(24), unit: 'cookies' }, '24 cookies'],
    [makeScale(1, 3), undefined, '1/3×'],
    [makeScale(2), { unit: 'a big pot' }, '2×'],
  ])('says what a dish at %o of %o makes', (scale, recipeYield, words) => {
    expect(describeDishMakes({ scale, yield: recipeYield as never })).toBe(words)
  })
})

describe('groupTimelineByDay', () => {
  it('lists rows under no heading when all are on the serving day, and marks the first of each dish', () => {
    const days = groupTimelineByDay(
      [makeEntry('2026-12-25T12:30:00', 'Start', 'Roast turkey', 'a'), makeEntry('2026-12-25T14:30:00', 'StartCooking', 'Roast turkey', 'a'), makeEntry('2026-12-25T17:00:00', 'Serve')],
      '2026-12-25',
    )

    expect(days).toHaveLength(1)
    expect(days[0]!.heading).toBeNull()
    expect(days[0]!.rows.map((row) => [row.kind, row.first])).toEqual([
      ['Start', true],
      ['StartCooking', false],
      ['Serve', false],
    ])
  })

  it('heads every day, serving day included, when some entry falls on an earlier day', () => {
    const days = groupTimelineByDay([makeEntry('2026-12-24T19:00:00', 'Start', 'Ham', 'h'), makeEntry('2026-12-25T10:00:00', 'Serve')], '2026-12-25')

    expect(days.map((day) => day.heading)).toEqual(['Thursday 24 December', 'Friday 25 December'])
  })
})

describe('listUnplacedDishes', () => {
  it('names the dishes with no times and those whose recipe is gone, in the menu order', () => {
    const makeDish = (id: string, recipeGone = false) => ({ id, recipeId: `r-${id}`, title: id, scale: makeScale(1), recipeGone })
    const menu = { dishes: [makeDish('turkey'), makeDish('gone', true), makeDish('rolls')], untimedDishIds: ['rolls'] } as unknown as MenuDetail

    expect(listUnplacedDishes(menu).map((dish) => dish.id)).toEqual(['gone', 'rolls'])
  })
})
