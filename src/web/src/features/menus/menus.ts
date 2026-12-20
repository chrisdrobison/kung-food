import type { MenuDetail, MenuSummaryDetail, MenuTimelineEntryDetail } from '@/api'
import { dayInWords, dayMonthShort } from '@/features/planning/weekDates'

export const needsConnection = 'Menus need a connection.'
export const nameMaxLength = 80
export const defaultServeTime = '18:00'

export const dishCountWords = (count: number) => (count === 1 ? '1 dish' : `${count} dishes`)

/** "Fri 25 Dec, 17:00", with the year when it is not the year of <today>: "Thu 27 Nov 2025, 17:00". */
export const menuWhen = (date: string, time: string, today: string) =>
  `${dayMonthShort(date)}${date.slice(0, 4) === today.slice(0, 4) ? '' : ` ${date.slice(0, 4)}`}, ${time}`

/** "Friday 25 December at 17:00". */
export const menuWhenInWords = (date: string, time: string) => `${dayInWords(date)} at ${time}`

const byWhen = (a: MenuSummaryDetail, b: MenuSummaryDetail) => a.date.localeCompare(b.date) || a.serveTime.localeCompare(b.serveTime)

/** Menus on or after the device's today, soonest first, and older ones, newest first. */
export function splitMenus(menus: MenuSummaryDetail[], today: string) {
  return {
    comingUp: menus.filter((menu) => menu.date >= today).sort(byWhen),
    past: menus.filter((menu) => menu.date < today).sort((a, b) => byWhen(b, a)),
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

const dayOf = (at: string) => at.slice(0, 10)
const timeOf = (at: string) => at.slice(11, 16)

/** The timeline's rows grouped by day; each day has a heading only when some entry falls before the serving day. */
export function timelineDays(entries: MenuTimelineEntryDetail[], servingDay: string): TimelineDay[] {
  const headed = entries.some((entry) => dayOf(entry.at) < servingDay)
  const days: { day: string; rows: TimelineRow[] }[] = []
  entries.forEach((entry, at) => {
    const day = dayOf(entry.at)
    let group = days.find((existing) => existing.day === day)
    if (!group) days.push((group = { day, rows: [] }))
    group.rows.push({ key: `${at}`, time: timeOf(entry.at), label: labels[entry.kind], title: entry.title ?? null, dishId: entry.dishId ?? null })
  })
  return days.map((group) => ({ heading: headed ? dayInWords(group.day) : null, rows: group.rows }))
}

/** The dishes with no time to count back from, in the menu's order. */
export const untimedDishes = (menu: MenuDetail) => menu.untimedDishIds.map((id) => menu.dishes.find((dish) => dish.id === id)).filter((dish) => dish !== undefined)
