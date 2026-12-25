import { describe, expect, it } from 'vitest'
import type { MenuDetail, MenuTimelineEntryDetail } from '@/api'
import { buildMenuAxis, buildMenuBars, findPlaceOnAxis } from './menuBars'

const makeEntry = (at: string, kind: MenuTimelineEntryDetail['kind'], dishId?: string): MenuTimelineEntryDetail => ({ at, kind, dishId, title: dishId })
const makeMenu = (serve: string, ...entries: MenuTimelineEntryDetail[]): MenuDetail => ({
  id: 'm',
  name: 'Menu',
  date: serve.slice(0, 10),
  serveTime: serve.slice(11, 16),
  dishes: [],
  timeline: [...entries, makeEntry(serve, 'Serve')],
  untimedDishIds: [],
})
const serving = '2026-12-31T19:00:00'
const readLabels = (menu: MenuDetail, width: number) => buildMenuAxis(menu, width)!.ticks.map((tick) => tick.label)

describe('the bars of a menu', () => {
  it('run from the start to serving, cooking from the start cooking, with the times in words', () => {
    const bars = buildMenuBars(makeMenu(serving, makeEntry('2026-12-31T16:00:00', 'Start', 'lamb'), makeEntry('2026-12-31T16:20:00', 'StartCooking', 'lamb')))

    // The scale runs from 3 pm, the last whole hour before the first start, to 7 pm.
    expect(bars).toEqual([{ dishId: 'lamb', from: 0.25, cooking: 160 / 180, words: 'Start 4:00 pm, cook 4:20 pm' }])
  })

  it('are all dark for a dish that is all cooking and all light for one with no cook time', () => {
    const bars = buildMenuBars(makeMenu(serving, makeEntry('2026-12-31T18:15:00', 'StartCooking', 'cake'), makeEntry('2026-12-31T18:50:00', 'Start', 'salad')))

    expect(bars.map((bar) => [bar.cooking, bar.words])).toEqual([
      [1, 'Start cooking 6:15 pm'],
      [0, 'Start 6:50 pm'],
    ])
  })

  it('name the day of a time before the serving day', () => {
    const bars = buildMenuBars(makeMenu('2026-12-31T12:00:00', makeEntry('2026-12-30T19:00:00', 'Start', 'ham'), makeEntry('2026-12-31T09:00:00', 'StartCooking', 'ham')))

    expect(bars[0]!.words).toBe('Start Wed 7:00 pm, cook 9:00 am')
  })
})

describe('the scale above the bars', () => {
  const afternoon = makeMenu(serving, makeEntry('2026-12-31T15:00:00', 'Start', 'cake'))

  it('begins at the last whole hour before the first start and ends at serving', () => {
    const axis = buildMenuAxis(afternoon, 600)!

    expect([axis.start, axis.end, axis.serveLabel]).toEqual(['2026-12-31T14:00:00', serving, 'Serve 7:00 pm'])
    expect(axis.ticks[0]).toEqual({ at: 0, label: '2 pm' })
    expect(findPlaceOnAxis(axis, '2026-12-31T16:30:00')).toBe(0.5)
    expect(findPlaceOnAxis(axis, '2026-12-31T13:00:00')).toBeNull()
  })

  it('leaves out the hours that would touch each other or the serving label', () => {
    expect(readLabels(afternoon, 600)).toEqual(['2 pm', '3 pm', '4 pm', '5 pm', '6 pm'])
    expect(readLabels(afternoon, 260)).toEqual(['2 pm', '4 pm'])
    expect(readLabels(makeMenu(serving, makeEntry('2026-12-31T09:00:00', 'Start', 'ham')), 260)).toEqual(['9 am', '12 pm', '3 pm'])
  })

  it.each([260, 430, 600, 900])('keeps every label of a start three hours or three days before serving apart at %i px', (width) => {
    for (const first of ['2026-12-31T16:00:00', '2026-12-28T19:00:00', '2026-12-10T19:00:00']) {
      const axis = buildMenuAxis(makeMenu(serving, makeEntry(first, 'Start', 'x')), width)!
      const places = axis.ticks.map((tick) => tick.at * width)

      expect(places.length).toBeGreaterThan(0)
      expect(places.length).toBeLessThan(20)
      places.slice(1).forEach((place, i) => expect(place - places[i]!).toBeGreaterThanOrEqual(55))
      expect(width - places.at(-1)!).toBeGreaterThanOrEqual(84)
    }
  })

  it('reads a midnight as its day and steps in whole days for a long span', () => {
    expect(readLabels(makeMenu('2026-12-25T03:00:00', makeEntry('2026-12-24T22:00:00', 'Start', 'x')), 600)).toContain('Fri 25')
    expect(readLabels(makeMenu(serving, makeEntry('2026-12-25T19:00:00', 'Start', 'x')), 600)).toEqual(['Sat 26', 'Sun 27', 'Mon 28', 'Tue 29', 'Wed 30'])
  })

  it('is absent when no dish has a time', () => {
    expect(buildMenuAxis(makeMenu(serving), 600)).toBeNull()
  })
})
