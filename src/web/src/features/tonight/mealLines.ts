import type { PlannedMealDetail } from '@/api'
import { formatWeekday } from '@/shared/weekDates'
import { formatMinutes } from '@/shared/formatMinutes'

/** What stands under a meal's name in a row or a tile. */
export function describeMealLines(meal: PlannedMealDetail, more = 0): string[] {
  return [
    meal.recipeGone ? 'This recipe was deleted.' : '',
    meal.kind === 'Leftovers' && meal.sourceDay ? `Cooked on ${formatWeekday(meal.sourceDay)}` : '',
    meal.kind === 'Recipe' && meal.totalMinutes != null ? formatMinutes(Number(meal.totalMinutes)) : '',
    meal.recipeId || meal.recipeGone ? '' : (meal.note ?? ''),
    more > 0 ? `and ${more} more` : '',
  ].filter(Boolean)
}
