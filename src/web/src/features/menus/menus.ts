import type { MenuDetail, MenuListItem, MenuTimelineEntryDetail } from '@/api'
import { formatDayInWords, formatShortDayMonth } from '@/features/planning/weekDates'

export const needsConnection = 'Menus need a connection.'
export const nameMaxLength = 80
export const defaultServeTime = '18:00'

export const formatDishCount = (count: number) => (count === 1 ? '1 dish' : `${count} dishes`)

/** "Fri 25 Dec, 17:00", with the year when it is not the year of <today>: "Thu 27 Nov 2025, 17:00". */
export const formatMenuTime = (date: string, time: string, today: string) =>
  `${formatShortDayMonth(date)}${date.slice(0, 4) === today.slice(0, 4) ? '' : ` ${date.slice(0, 4)}`}, ${time}`

/** "Friday 25 December at 17:00". */
export const formatMenuTimeInWords = (date: string, time: string) => `${formatDayInWords(date)} at ${time}`

const compareByServingTime = (a: MenuListItem, b: MenuListItem) => a.date.localeCompare(b.date) || a.serveTime.localeCompare(b.serveTime)

/** Menus on or after the device's today, soonest first, and older ones, newest first. */
export function splitMenus(menus: MenuListItem[], today: string) {
  return {
    comingUp: menus.filter((menu) => menu.date >= today).sort(compareByServingTime),
    past: menus.filter((menu) => menu.date < today).sort((a, b) => compareByServingTime(b, a)),
  }
}

export interface TimelineRow {
  key: string
  time: string
  label: 'Start' | 'Start cooking' | 'Serve'
  title: string | null
  dishId: string | null
}

export interface TimelineDay {
  /** "Thursday 24 December", null when the whole timeline is on the serving day. */
  heading: string | null
  rows: TimelineRow[]
}

const labels = { Start: 'Start', StartCooking: 'Start cooking', Serve: 'Serve' } as const

const getDay = (at: string) => at.slice(0, 10)
const getTime = (at: string) => at.slice(11, 16)

/** The timeline's rows grouped by day; each day has a heading only when some entry falls before the serving day. */
export function groupTimelineByDay(entries: MenuTimelineEntryDetail[], servingDay: string): TimelineDay[] {
  const headed = entries.some((entry) => getDay(entry.at) < servingDay)
  const days: { day: string; rows: TimelineRow[] }[] = []
  entries.forEach((entry, at) => {
    const day = getDay(entry.at)
    let group = days.find((existing) => existing.day === day)
    if (!group) days.push((group = { day, rows: [] }))
    group.rows.push({ key: `${at}`, time: getTime(entry.at), label: labels[entry.kind], title: entry.title ?? null, dishId: entry.dishId ?? null })
  })
  return days.map((group) => ({ heading: headed ? formatDayInWords(group.day) : null, rows: group.rows }))
}

/** The dishes with no time to count back from, in the menu's order. */
export const listUntimedDishes = (menu: MenuDetail) => menu.untimedDishIds.map((id) => menu.dishes.find((dish) => dish.id === id)).filter((dish) => dish !== undefined)
