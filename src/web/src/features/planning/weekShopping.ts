import type { PlannedMealDetail, WeekPlanDetail } from '@/api'
import { compareByPlace } from './plannedMeals'

/** The recipe meals neither cooked nor skipped whose recipe exists, of any day, in the order of the week. */
export const listShoppableMeals = (week: WeekPlanDetail) =>
  week.meals.filter((meal) => meal.kind === 'Recipe' && !meal.recipeGone && meal.outcome.kind === 'None').sort(compareByPlace)

export const listMealsToShop = (week: WeekPlanDetail, today: string) => listShoppableMeals(week).filter((meal) => meal.day >= today)

/** The meals to shop for of each recipe that has one not added: the list keeps one share per recipe, so they go together. */
export function listMealsToPutOn(week: WeekPlanDetail, today: string): PlannedMealDetail[] {
  const meals = listMealsToShop(week, today)
  const waiting = new Set(meals.filter((meal) => !meal.shopped).map((meal) => meal.recipeId))
  return meals.filter((meal) => waiting.has(meal.recipeId))
}

export const formatThingCount = (count: number) => (count === 1 ? '1 thing' : `${count} things`)

export const formatPutOnWords = (count: number) => `${formatThingCount(count)} to put on the list`

/** What a held recipe would put on the list. */
export const formatAddsWords = (count: number) => (count === 0 ? 'Adds nothing' : `Adds ${formatThingCount(count)}`)

export const formatAddedWords = (count: number) => `${formatThingCount(count)} ${count === 1 ? 'is' : 'are'} on the shopping list.`

const namedMost = 8

/** "Left out, in the pantry: rice (low), eggs."; empty when nothing was. */
export function formatLeftOutWords(foods: readonly { name: string; low: boolean }[]) {
  if (foods.length === 0) return ''
  const named = foods.slice(0, namedMost).map((food) => `${food.name.toLowerCase()}${food.low ? ' (low)' : ''}`)
  const more = foods.length - named.length
  return more > 0 ? `Left out, in the pantry: ${named.join(', ')}, and ${more} more.` : `Left out, in the pantry: ${named.join(', ')}.`
}
