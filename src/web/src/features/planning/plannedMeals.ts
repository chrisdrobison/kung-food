import type { PlannedMealDetail, WeekPlanDetail } from '@/api'
import { listWeekDays } from '@/shared/weekDates'
import type { AppIconName } from '@/ui/icons'

export const compareByPlace = (a: PlannedMealDetail, b: PlannedMealDetail) => a.day.localeCompare(b.day) || Number(a.position) - Number(b.position)

/** What a meal is called: its recipe or typed title, leftovers (of a recipe when they name one), or eating out. */
export function getMealName(meal: PlannedMealDetail) {
  if (meal.kind !== 'Leftovers') return meal.title ?? 'Eating out'
  if (meal.title) return `Leftovers of ${meal.title}`
  return meal.leftoversOf ? 'Leftovers of a meal' : 'Leftovers'
}

/** The icon that stands for a meal with no picture. */
export const getMealIcon = (meal: PlannedMealDetail): AppIconName =>
  meal.kind === 'EatingOut' ? 'lucide:store' : meal.kind === 'Leftovers' ? 'lucide:soup' : 'lucide:utensils'

/**
 * The places in `day` that keep every leftovers meal after the meal it is of, counted among the day's other meals as the server counts.
 * The server decides; this only keeps the page from offering what it would refuse.
 */
export function findAllowedPlaces(meal: PlannedMealDetail, meals: PlannedMealDetail[], day: string): number[] {
  const others = meals.filter((other) => other.day === day && other.id !== meal.id).sort(compareByPlace)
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

/** Whether a meal asks "How was it?": a recipe meal with its recipe, on `today` (the device's date) or earlier, with nothing recorded for it. */
export const isAwaitingOutcome = (meal: PlannedMealDetail, today: string) =>
  meal.kind === 'Recipe' && !meal.recipeGone && meal.day <= today && meal.outcome.kind === 'None'

/** How many meals of the week ask. */
export const countAwaitingMeals = (week: WeekPlanDetail | null, today: string) => (week?.meals ?? []).filter((meal) => isAwaitingOutcome(meal, today)).length

/** "1 meal from last week has no answer." */
export const formatWaitingWords = (count: number) =>
  count === 1 ? '1 meal from last week has no answer.' : `${count} meals from last week have no answer.`

/** Why Suggest a dinner is off while online, or null. */
export const getSuggestDisabledReason = (week: WeekPlanDetail, today: string) =>
  listWeekDays(week.week).some((day) => day >= today) ? null : 'This week is over.'

/** Why Add to shopping is off while online, or null. */
export const getShopDisabledReason = (week: WeekPlanDetail) =>
  week.meals.some((meal) => meal.kind === 'Recipe' && !meal.recipeGone) ? null : 'This week has no recipe to add.'

/** The id of the page's one sentence about being offline, which the buttons it turns off point at. */
export const offlineNoteId = 'plan-offline-note'
export const suggestNoteId = 'plan-suggest-note'
export const shopNoteId = 'plan-shop-note'
