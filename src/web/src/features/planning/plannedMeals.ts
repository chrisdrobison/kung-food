import type { PlannedMealDetail } from '@/api'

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
