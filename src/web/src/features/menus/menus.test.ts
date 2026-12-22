import { describe, expect, it } from 'vitest'
import type { MenuDetail, MenuListItem, MenuTimelineEntryDetail } from '@/api'
import { formatDishCount, formatMenuTime, formatMenuTimeInWords, splitMenus, groupTimelineByDay, listUntimedDishes } from './menus'

const makeSummary = (name: string, date: string, serveTime = '17:00'): MenuListItem => ({ id: name, name, date, serveTime, dishCount: 0 })
const makeEntry = (at: string, kind: MenuTimelineEntryDetail['kind'], title?: string, dishId?: string): MenuTimelineEntryDetail => ({ at, kind, title, dishId })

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
  it('says the day short in a list and long on the page', () => {
    expect(formatMenuTime('2026-12-25', '17:00', '2026-12-20')).toBe('Fri 25 Dec, 17:00')
    expect(formatMenuTime('2025-11-27', '17:00', '2026-12-20')).toBe('Thu 27 Nov 2025, 17:00')
    expect(formatMenuTimeInWords('2026-12-25', '17:00')).toBe('Friday 25 December at 17:00')
  })

  it('counts dishes', () => {
    expect([0, 1, 6].map(formatDishCount)).toEqual(['0 dishes', '1 dish', '6 dishes'])
  })
})

describe('groupTimelineByDay', () => {
  it('lists rows with their time, label and dish under no heading when all are on the serving day', () => {
    const days = groupTimelineByDay(
      [makeEntry('2026-12-25T12:30:00', 'Start', 'Roast turkey', 'a'), makeEntry('2026-12-25T14:30:00', 'StartCooking', 'Roast turkey', 'a'), makeEntry('2026-12-25T17:00:00', 'Serve')],
      '2026-12-25',
    )

    expect(days).toHaveLength(1)
    expect(days[0]!.heading).toBeNull()
    expect(days[0]!.rows.map((row) => [row.time, row.label, row.title])).toEqual([
      ['12:30', 'Start', 'Roast turkey'],
      ['14:30', 'Start cooking', 'Roast turkey'],
      ['17:00', 'Serve', null],
    ])
  })

  it('heads every day, serving day included, when some entry falls on an earlier day', () => {
    const days = groupTimelineByDay([makeEntry('2026-12-24T19:00:00', 'Start', 'Ham', 'h'), makeEntry('2026-12-25T10:00:00', 'Serve')], '2026-12-25')

    expect(days.map((day) => day.heading)).toEqual(['Thursday 24 December', 'Friday 25 December'])
    expect(days.map((day) => day.rows.map((row) => row.time))).toEqual([['19:00'], ['10:00']])
  })
})

describe('listUntimedDishes', () => {
  it('names the dishes the server says have no times, in the menu order', () => {
    const makeDish = (id: string, title: string) => ({ id, recipeId: `r-${id}`, title, scale: { numerator: 1, denominator: 1 }, recipeGone: false })
    const menu = {
      dishes: [makeDish('a', 'Roast turkey'), makeDish('b', 'Rolls'), makeDish('c', 'Cranberry sauce')],
      untimedDishIds: ['c', 'b'],
    } as unknown as MenuDetail

    expect(listUntimedDishes(menu).map((d) => d.title)).toEqual(['Cranberry sauce', 'Rolls'])
  })
})
