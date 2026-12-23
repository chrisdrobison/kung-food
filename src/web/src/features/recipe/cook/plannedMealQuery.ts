import type { LocationQuery } from 'vue-router'
import type { CookLogPlannedMeal } from '@/api'
import { isDate, isMonday } from '@/features/planning/weekDates'

const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i

/** The planned meal an address names, or nothing when the week is not a Monday or the meal is not an id. */
export function readPlannedMeal({ week, meal }: LocationQuery): CookLogPlannedMeal | undefined {
  return typeof week === 'string' && isDate(week) && isMonday(week) && typeof meal === 'string' && uuid.test(meal)
    ? { week, mealId: meal }
    : undefined
}
