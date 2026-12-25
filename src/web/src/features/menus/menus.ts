import type { MenuDetail, MenuDishDetail, MenuListItem, MenuTimelineEntryDetail } from '@/api'
import { formatScaleText } from '@/features/cookLog/cookLog'
import { formatDayInWords, formatShortDayMonth } from '@/features/planning/weekDates'
import { toRecipeYield } from '@/features/recipe/recipeFromApi'
import { parseScale } from '@/features/recipe/recipeModel'
import { computeServings } from '@/features/recipe/servings'
import { formatYield, type Rational } from '@/kitchen'
import { formatClockTime, readDay } from './menuTimes'

export const needsConnection = 'Menus need a connection.'
export const nameMaxLength = 80
export const defaultServeTime = '18:00'
export const defaultPeople = 4
export const maxPeople = 100
/** The server takes no part of a scale above this. */
export const largestScalePart = 1_000_000

const writeYear = (date: string, today: string) => (date.slice(0, 4) === today.slice(0, 4) ? '' : ` ${date.slice(0, 4)}`)

/** "Thursday 31 December, 7:00 pm", with the year when it is not the year of `today`. */
export const formatMenuWhen = (date: string, serveTime: string, today: string) => `${formatDayInWords(date)}${writeYear(date, today)}, ${formatClockTime(serveTime)}`

/** "Thu 26 Nov", with the year when it is not this year. */
export const formatPastDay = (date: string, today: string) => `${formatShortDayMonth(date)}${writeYear(date, today)}`

/** "For 8 · first start 3:00 pm", or the part of it there is; null when there is neither. */
export function describeMenuFacts(people: number | string | null | undefined, firstStartAt: string | null | undefined, date: string) {
  const who = people == null ? null : `For ${people}`
  if (!firstStartAt) return who
  const day = readDay(firstStartAt)
  const start = `first start ${day < date ? `${formatShortDayMonth(day)}, ` : ''}${formatClockTime(firstStartAt)}`
  return who ? `${who} · ${start}` : start.charAt(0).toUpperCase() + start.slice(1)
}

const shownOnCard = 5

/** The dishes' names as a card writes them: all up to six, else five and how many more. */
export function listCardDishes(titles: string[]) {
  if (titles.length <= shownOnCard + 1) return titles
  return [...titles.slice(0, shownOnCard), `and ${titles.length - shownOnCard} more`]
}

const servingUnits = new Set(['', 'serving', 'servings', 'portion', 'portions', 'person', 'persons', 'people'])

export const isCountingServings = (unit: string | undefined) => servingUnits.has((unit ?? '').trim().toLowerCase())

const readScale = (dish: Pick<MenuDishDetail, 'scale'>) => parseScale(formatScaleText(dish.scale))

/** The dish's scale as a number of times: "1/3×". */
export const formatDishScale = (dish: Pick<MenuDishDetail, 'scale'>) => `${formatScaleText(dish.scale)}×`

/** "Serves 8", "Serves 8 to 12", "24 cookies", or the scale when the recipe has no amount. */
export function describeDishMakes(dish: Pick<MenuDishDetail, 'scale' | 'yield'>) {
  const recipeYield = toRecipeYield(dish.yield)
  if (!recipeYield?.amount) return formatDishScale(dish)
  const scale = readScale(dish)
  const count = (amount: Rational) => formatYield({ amount: computeServings(amount, scale) })
  const made = recipeYield.amountTo ? `${count(recipeYield.amount)} to ${count(recipeYield.amountTo)}` : count(recipeYield.amount)
  return isCountingServings(recipeYield.unit) ? `Serves ${made}` : `${made} ${recipeYield.unit}`
}

/** Where a dish's recipe is read at the dish's scale. */
export function buildDishAddress(dish: Pick<MenuDishDetail, 'recipeId' | 'scale'>) {
  const scale = formatScaleText(dish.scale)
  return { path: `/recipes/${dish.recipeId}`, query: scale === '1' ? {} : { scale } }
}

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
  at: string
  kind: MenuTimelineEntryDetail['kind']
  dishId: string | null
  title: string | null
  /** Whether this is the dish's first row, which shows its picture and name. */
  first: boolean
}

export interface TimelineDay {
  /** "Thursday 24 December", null when the whole timeline is on the serving day. */
  heading: string | null
  rows: TimelineRow[]
}

/** The timeline's rows grouped by day; each day has a heading only when some entry falls before the serving day. */
export function groupTimelineByDay(entries: MenuTimelineEntryDetail[], servingDay: string): TimelineDay[] {
  const headed = entries.some((entry) => readDay(entry.at) < servingDay)
  const days: { day: string; rows: TimelineRow[] }[] = []
  const begun = new Set<string>()
  entries.forEach((entry, at) => {
    const day = readDay(entry.at)
    let group = days.find((existing) => existing.day === day)
    if (!group) days.push((group = { day, rows: [] }))
    const dishId = entry.dishId ?? null
    group.rows.push({ key: `${at}`, at: entry.at, kind: entry.kind, dishId, title: entry.title ?? null, first: !!dishId && !begun.has(dishId) })
    if (dishId) begun.add(dishId)
  })
  return days.map((group) => ({ heading: headed ? formatDayInWords(group.day) : null, rows: group.rows }))
}

/** The dishes the timeline leaves out: those with no times and those whose recipe is gone, in the menu's order. */
export const listUnplacedDishes = (menu: MenuDetail) => menu.dishes.filter((dish) => dish.recipeGone || menu.untimedDishIds.includes(dish.id))
