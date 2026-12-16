import type { PlannedMealDetail, WeekPlanDetail } from '@/api'
import { weekDays } from './weekDates'

export const byPlace = (a: PlannedMealDetail, b: PlannedMealDetail) => a.day.localeCompare(b.day) || Number(a.position) - Number(b.position)

/** What a meal is called: its recipe, "Leftovers of" it, or eating out. */
export const mealName = (meal: PlannedMealDetail) =>
  meal.kind === 'Leftovers' ? `Leftovers of ${meal.title ?? 'a meal'}` : (meal.title ?? 'Eating out')

/** The recipe meals leftovers on `day` can be of: cooked on an earlier day of the week, or on the day itself. */
export const sourcesFor = (meals: PlannedMealDetail[], day: string) =>
  meals.filter((meal) => meal.kind === 'Recipe' && !meal.recipeGone && meal.day <= day).sort(byPlace)

/**
 * The places in `day` that keep every leftovers meal after the meal it is of, counted among the day's other meals as the server counts.
 * The server decides; this only keeps the page from offering what it would refuse.
 */
export function allowedPlaces(meal: PlannedMealDetail, meals: PlannedMealDetail[], day: string): number[] {
  const others = meals.filter((other) => other.day === day && other.id !== meal.id).sort(byPlace)
  const every = Array.from({ length: others.length + 1 }, (_, at) => at)
  if (meal.kind === 'Leftovers') {
    const source = meals.find((other) => other.id === meal.leftoversOf)
    if (!source || day > source.day) return every
    if (day < source.day) return []
    return every.filter((at) => at > others.findIndex((other) => other.id === source.id))
  }
  const leftovers = meals.filter((other) => other.leftoversOf === meal.id)
  if (leftovers.some((other) => other.day < day)) return []
  const first = others.findIndex((other) => other.leftoversOf === meal.id)
  return first < 0 ? every : every.filter((at) => at <= first)
}

/** Whether a meal asks "How did it go?": a recipe meal with its recipe, on `today` (the device's date) or earlier, with nothing recorded for it. */
export const asks = (meal: PlannedMealDetail, today: string) =>
  meal.kind === 'Recipe' && !meal.recipeGone && meal.day <= today && meal.outcome.kind === 'None'

/** How many meals of the week ask. */
export const waitingIn = (week: WeekPlanDetail | null, today: string) => (week?.meals ?? []).filter((meal) => asks(meal, today)).length

/** "2 meals are waiting for an answer: 1 this week, 1 last week." in the words that are true of the counts. */
export function waitingWords(thisWeek: number, lastWeek: number) {
  const total = thisWeek + lastWeek
  const meals = total === 1 ? '1 meal is' : `${total} meals are`
  if (thisWeek > 0 && lastWeek > 0) return `${meals} waiting for an answer: ${thisWeek} this week, ${lastWeek} last week.`
  if (lastWeek > 0) return `${meals} waiting for an answer from last week.`
  return `${meals} waiting for an answer.`
}

/** Why Suggest meals is off while online, or null. */
export const suggestReason = (week: WeekPlanDetail, today: string) =>
  weekDays(week.week).some((day) => day >= today) ? null : 'This week is over.'

/** Why Add to shopping is off while online, or null. */
export const shopReason = (week: WeekPlanDetail) =>
  week.meals.some((meal) => meal.kind === 'Recipe' && !meal.recipeGone) ? null : 'This week has no recipe to add.'

/** The id of the page's one sentence about being offline, which the buttons it turns off point at. */
export const offlineNoteId = 'plan-offline-note'
export const suggestNoteId = 'plan-suggest-note'
export const shopNoteId = 'plan-shop-note'
