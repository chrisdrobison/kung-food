import type { NewPlannedMeal, PlannedMealDetail, WeekPlanDetail } from '@/api'
import { findAllowedPlaces, getMealName } from './plannedMeals'
import * as planning from './planningSource'
import { getMonday } from '@/shared/weekDates'

/** A meal as `old` was, to add again. */
export const copyMeal = (old: PlannedMealDetail): NewPlannedMeal => ({
  day: old.day,
  kind: old.kind,
  ...(old.eaterIds.length > 0 ? { eaterIds: old.eaterIds } : {}),
  ...(old.note ? { note: old.note } : {}),
  ...(old.kind === 'Recipe' ? { recipeId: old.recipeId, scale: old.scale } : {}),
  ...(old.kind === 'Leftovers' && old.leftoversOf ? { leftoversOf: old.leftoversOf } : {}),
  ...(old.kind === 'Custom' ? { title: old.title } : {}),
})

/** The meal `after` holds that `before` does not. */
export const findAddedMeal = (before: WeekPlanDetail | null | undefined, after: WeekPlanDetail) =>
  after.meals.find((meal) => !before?.meals.some((held) => held.id === meal.id))!

/** The page's own weeks, which the swaps read and write. */
export interface HeldWeeks {
  readHeld: (monday: string) => WeekPlanDetail | undefined | Promise<WeekPlanDetail | undefined>
  keepWeek: (week: WeekPlanDetail) => void
  reload: () => Promise<unknown>
  readToday: () => string
}

/** Changes of the plan made of more than one request: putting a meal in another's place, and taking that back. */
export function createMealSwaps(weeks: HeldWeeks) {
  /** Adds `meal` where `old` is, then removes `old`. Answers with the meal added, or with why nothing or only part of it was done. */
  async function replaceMeal(old: PlannedMealDetail, meal: NewPlannedMeal) {
    const monday = getMonday(old.day)
    let week: WeekPlanDetail
    let added: PlannedMealDetail
    try {
      const before = await weeks.readHeld(monday)
      week = await planning.addMeal(monday, meal)
      added = findAddedMeal(before, week)
    } catch (error) {
      return { added: null, failed: planning.getFailureMessage(error) }
    }
    try {
      if (week.meals.filter((other) => other.day === old.day).length > 2) {
        const allowed = findAllowedPlaces(added, week.meals, old.day)
        const place = allowed.includes(Number(old.position)) ? Number(old.position) : allowed[0]
        if (place !== undefined) week = await planning.placeMeal(monday, added.id, old.day, place)
      }
      week = await planning.removeMeal(monday, old.id)
      weeks.keepWeek(week)
    } catch {
      await weeks.reload()
      return { added, failed: `Both ${getMealName(added)} and ${getMealName(old)} are planned.` }
    }
    return { added: week.meals.find((other) => other.id === added.id) ?? added, failed: null }
  }

  /** Marks the meal added again as not cooked, when the old one was. Answers with why it was not. */
  async function skipAgain(old: PlannedMealDetail, back: PlannedMealDetail) {
    if (old.outcome.kind !== 'Skipped') return null
    try {
      weeks.keepWeek(await planning.skipMeal(getMonday(old.day), back.id, true, weeks.readToday()))
      return null
    } catch {
      return `${getMealName(old)} is planned again, but not marked as not cooked.`
    }
  }

  /** Puts `old` back where the meal that took its place is. Answers with why it could not. */
  async function undoSwap(old: PlannedMealDetail, added: PlannedMealDetail) {
    const { added: back, failed } = await replaceMeal(added, copyMeal(old))
    return failed ?? skipAgain(old, back!)
  }

  /** Puts a removed meal back on its day and at its place. Answers with why it could not. */
  async function restoreMeal(old: PlannedMealDetail) {
    const monday = getMonday(old.day)
    try {
      const before = await weeks.readHeld(monday)
      let week = await planning.addMeal(monday, copyMeal(old))
      const added = findAddedMeal(before, week)
      const allowed = findAllowedPlaces(added, week.meals, old.day)
      if (Number(added.position) !== Number(old.position) && allowed.includes(Number(old.position)))
        week = await planning.placeMeal(monday, added.id, old.day, Number(old.position))
      weeks.keepWeek(week)
      return await skipAgain(old, added)
    } catch (error) {
      return planning.getFailureMessage(error)
    }
  }

  return { replaceMeal, undoSwap, restoreMeal }
}
