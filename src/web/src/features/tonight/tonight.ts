import type { PantryDetail, PlannedEaterDetail, PlannedMealDetail, RecipeFoodConflictDetail, RecipePantryFitDetail, ShoppingListDetail } from '@/api'
import { toDayNumber } from '@/features/cookLog/cookLog'
import { getWeekday } from '@/features/pantry/pantryUseBy'
import { compareByPlace, isAwaitingOutcome } from '@/features/planning/plannedMeals'
import { addDays, getMonday } from '@/features/planning/weekDates'
import { formatAisleTitle } from '@/features/shopping/shoppingAmount'

const daysAsked = 7
const dueSoonDays = 7
const daysAhead = 5
const namesShown = 3

/** The Mondays of the weeks the page reads: last week for the question, this one, and the one the fifth day is in. */
export const listWeeksToRead = (today: string) => [...new Set([addDays(today, -daysAsked), today, addDays(today, daysAhead)].map(getMonday))]

/** The dinner of one day's meals: a recipe with no answer, else leftovers, else eating out, else the last. */
export function chooseDinner(meals: readonly PlannedMealDetail[]): PlannedMealDetail | undefined {
  const sorted = [...meals].sort(compareByPlace)
  return (
    sorted.find((meal) => meal.kind === 'Recipe' && !meal.recipeGone && meal.outcome.kind === 'None') ??
    sorted.find((meal) => meal.kind === 'Leftovers') ??
    sorted.find((meal) => meal.kind === 'EatingOut') ??
    sorted.at(-1)
  )
}

/** The day's meals apart from its dinner, in their order. */
export const listOtherMeals = (meals: readonly PlannedMealDetail[], dinner: PlannedMealDetail | undefined) =>
  meals.filter((meal) => meal.id !== dinner?.id).sort(compareByPlace)

export interface NextDay {
  day: string
  meal: PlannedMealDetail | undefined
  /** How many meals the day has beside the one shown. */
  more: number
}

/** The five days from tomorrow, each with its dinner. */
export const listNextDays = (today: string, meals: readonly PlannedMealDetail[]): NextDay[] =>
  Array.from({ length: daysAhead }, (_, at) => {
    const day = addDays(today, at + 1)
    const onDay = meals.filter((meal) => meal.day === day)
    return { day, meal: chooseDinner(onDay), more: Math.max(0, onDay.length - 1) }
  })

/** The newest recipe meal of the 7 days before today that nobody has answered. */
export const findMealToAsk = (meals: readonly PlannedMealDetail[], today: string) =>
  meals
    .filter((meal) => meal.day < today && meal.day >= addDays(today, -daysAsked) && isAwaitingOutcome(meal, today))
    .sort(compareByPlace)
    .at(-1)

const joinWithAnd = (words: readonly string[]) => (words.length < 2 ? words.join('') : `${words.slice(0, -1).join(', ')} and ${words.at(-1)}`)

/** Who eats a meal, in words; null for a household of one, or when no eater of the meal is left. */
export function describeEaters(meal: PlannedMealDetail, eaters: readonly PlannedEaterDetail[]): string | null {
  if (eaters.length < 2) return null
  if (meal.everyone) return 'Everyone is eating'
  const names = eaters.filter((eater) => meal.eaterIds.includes(eater.id)).map((eater) => eater.name)
  if (names.length === 0) return null
  return names.length === 1 ? `Only ${names[0]} is eating` : `${joinWithAnd(names)} are eating`
}

export interface PantryWords {
  /** "You have 9 of 11 ingredients." or "You have everything." */
  lead: string
  /** At most three foods still to buy, in lower case. */
  toBuy: string[]
  /** How many more foods are to buy than are named. */
  more: number
  rest: string[]
}

/** What the pantry says of tonight's recipe; null when it holds nothing or was not read. */
export function describePantryFit(fit: RecipePantryFitDetail | null): PantryWords | null {
  if (!fit?.stocked || fit.lines.length === 0) return null
  const have = fit.lines.filter((line) => line.fit === 'OnHand' || line.fit === 'Staple').length
  if (have === fit.lines.length) return { lead: 'You have everything.', toBuy: [], more: 0, rest: [] }
  const unrecognised = Number(fit.unrecognised)
  const substitutes = fit.substituted.length
  return {
    lead: `You have ${have} of ${fit.lines.length} ingredients.`,
    toBuy: fit.missing.slice(0, namesShown).map((name) => name.toLowerCase()),
    more: Math.max(0, fit.missing.length - namesShown),
    rest: [
      ...(unrecognised > 0 ? [`${unrecognised} to check.`] : []),
      ...(substitutes > 0 ? [`${substitutes} ${substitutes === 1 ? 'substitute' : 'substitutes'}.`] : []),
    ],
  }
}

export interface FoodToUse {
  id: string
  name: string
  /** The location's name, in lower case. */
  location: string
  /** The date as the desktop's list says it. */
  words: string
  /** The date as the phone's row says it. */
  rowWords: string
  tone: 'bad' | 'caution' | 'muted'
}

function formatPastDate(date: string, today: string) {
  const sameYear = date.slice(0, 4) === today.slice(0, 4)
  const words = new Date(toDayNumber(date) * 86_400_000).toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year: sameYear ? undefined : 'numeric', timeZone: 'UTC' })
  return `Was ${words}`
}

function describeUseBy(useBy: string, today: string): Pick<FoodToUse, 'words' | 'rowWords' | 'tone'> {
  const days = toDayNumber(useBy) - toDayNumber(today)
  if (days < 0) return { words: formatPastDate(useBy, today), rowWords: formatPastDate(useBy, today), tone: 'bad' }
  if (days === 0) return { words: 'Today', rowWords: 'Use today', tone: 'bad' }
  if (days === 1) return { words: 'Tomorrow', rowWords: 'Use tomorrow', tone: 'caution' }
  return { words: getWeekday(useBy), rowWords: `Use ${getWeekday(useBy)}`, tone: 'muted' }
}

/** The three foods to use soonest among those due in the next 7 days, today counted, or past, and not out, and how many more there are. */
export function listUseSoon(pantry: PantryDetail, today: string): { foods: FoodToUse[]; more: number } {
  const last = addDays(today, dueSoonDays - 1)
  const due = pantry.locations
    .flatMap((location) => location.stock.map((stock) => ({ stock, location: location.name.toLowerCase() })))
    .filter(({ stock }) => stock.state !== 'Out' && !!stock.useBy && stock.useBy <= last)
    .sort((a, b) => a.stock.useBy!.localeCompare(b.stock.useBy!) || a.stock.name.localeCompare(b.stock.name))
  return {
    foods: due.slice(0, namesShown).map(({ stock, location }) => ({ id: stock.id, name: stock.name, location, ...describeUseBy(stock.useBy!, today) })),
    more: Math.max(0, due.length - namesShown),
  }
}

export interface TypeToBuy {
  name: string
  count: number
}

/** How many items are not ticked, by type; past three types, the first two and "Everything else". */
export function countToBuy(list: ShoppingListDetail): { total: number; types: TypeToBuy[] } {
  const types = list.aisles
    .map((aisle) => ({ name: formatAisleTitle(aisle.aisle), count: aisle.items.filter((item) => !item.checked).length }))
    .filter((type) => type.count > 0)
  const total = types.reduce((sum, type) => sum + type.count, 0)
  if (types.length <= namesShown) return { total, types }
  const [first, second] = types
  return { total, types: [first!, second!, { name: 'Everything else', count: total - first!.count - second!.count }] }
}

export interface ShortWarning {
  key: string
  allergy: boolean
  text: string
}

const compareNames = (a: string, b: string) => a.localeCompare(b, undefined, { sensitivity: 'base' })

/** "Casey: sesame": one line for each eater and kind, allergies first. */
export function listShortWarnings(conflicts: readonly RecipeFoodConflictDetail[]): ShortWarning[] {
  const lines = new Map<string, RecipeFoodConflictDetail[]>()
  for (const conflict of conflicts) {
    const key = `${conflict.kind}:${conflict.eaterName}`
    lines.set(key, [...(lines.get(key) ?? []), conflict])
  }
  return [...lines.entries()]
    .map(([key, members]) => ({
      key,
      allergy: members[0]!.kind === 'Allergy',
      text: `${members[0]!.eaterName}: ${members.map((member) => member.foodName.toLowerCase()).sort(compareNames).join(', ')}`,
    }))
    .sort((a, b) => Number(b.allergy) - Number(a.allergy) || compareNames(a.text, b.text))
}
