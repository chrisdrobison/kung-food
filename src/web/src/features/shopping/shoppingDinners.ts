import type { PlannedMealDetail, ShoppingItemDetail } from '@/api'
import { compareByPlace } from '@/features/planning/plannedMeals'
import { addDays, formatShortDayMonth, formatWeekday } from '@/features/planning/weekDates'
import { listRecipes } from './shoppingAmount'

/** Each recipe's next dinner still to be cooked. */
export function findNextDinners(meals: readonly PlannedMealDetail[], today: string): Map<string, PlannedMealDetail> {
  const next = new Map<string, PlannedMealDetail>()
  for (const meal of [...meals].sort(compareByPlace)) {
    if (meal.kind !== 'Recipe' || meal.recipeGone || !meal.recipeId || meal.outcome.kind !== 'None' || meal.day < today) continue
    if (!next.has(meal.recipeId)) next.set(meal.recipeId, meal)
  }
  return next
}

export function formatDinnerDay(day: string | undefined, today: string) {
  if (!day) return 'Not planned yet'
  if (day === today) return 'Tonight'
  return day <= addDays(today, 6) ? formatWeekday(day) : formatShortDayMonth(day)
}

export interface DinnerThing {
  item: ShoppingItemDetail
  /** The other recipes that need it. */
  also: string[]
}

export interface DinnerGroup {
  recipeId: string
  title: string
  meal: PlannedMealDetail | undefined
  /** Null when no plan could be read. */
  day: string | null
  things: DinnerThing[]
}

/** The items under the soonest dinner that needs each, the unplanned recipes after by title, and the items no recipe needs. */
export function groupByDinner(items: readonly ShoppingItemDetail[], meals: readonly PlannedMealDetail[] | null, today: string) {
  const next = findNextDinners(meals ?? [], today)
  const compareRecipes = (a: { id: string; title: string }, b: { id: string; title: string }) => {
    const [one, two] = [next.get(a.id), next.get(b.id)]
    if (one && two) return compareByPlace(one, two)
    if (one || two) return one ? -1 : 1
    return a.title.localeCompare(b.title)
  }
  const groups = new Map<string, { recipe: { id: string; title: string }; things: DinnerThing[] }>()
  const rest: ShoppingItemDetail[] = []
  for (const item of items) {
    const [first, ...others] = listRecipes(item).sort(compareRecipes)
    if (!first) {
      rest.push(item)
      continue
    }
    const group = groups.get(first.id) ?? { recipe: first, things: [] }
    group.things.push({ item, also: others.map((recipe) => recipe.title) })
    groups.set(first.id, group)
  }
  const dinners: DinnerGroup[] = [...groups.values()]
    .sort((a, b) => compareRecipes(a.recipe, b.recipe))
    .map(({ recipe, things }) => ({
      recipeId: recipe.id,
      title: recipe.title,
      meal: next.get(recipe.id),
      day: meals ? formatDinnerDay(next.get(recipe.id)?.day, today) : null,
      things,
    }))
  return { dinners, rest }
}
