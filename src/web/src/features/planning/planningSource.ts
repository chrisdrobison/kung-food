import {
  ApiProblem,
  addPlannedMeal,
  acceptWeekProposal,
  addWeekToShoppingList,
  changePlannedMeal,
  getRecipePlanned,
  getWeekPlan,
  placePlannedMeal,
  proposeWeek,
  readWeekWishes,
  removePlannedMeal,
  skipPlannedMeal,
  type Fraction,
  type NewPlannedMeal,
  type WeekAddedToShoppingListDetail,
  type ProposalLockRequest,
  type ProposalNightRequest,
  type ProposalPantryFirst,
  type ProposalPickRequest,
  type ProposalPreferenceRequest,
  type WeekProposalDetail,
  type WeekWishesDetail,
  type WeekPlanDetail,
} from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { toFailure } from '@/features/recipe/recipeSource'
import { formatDayInWords } from './weekDates'

export const needsConnection = 'The week plan needs a connection.'

export async function loadWeek(monday: string, signal?: AbortSignal): Promise<WeekPlanDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await getWeekPlan({ path: { householdId, monday }, signal })).data
}

export async function addMeal(monday: string, meal: NewPlannedMeal): Promise<WeekPlanDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await addPlannedMeal({ path: { householdId, monday }, body: meal })).data
}

export async function changeMeal(
  monday: string,
  mealId: string,
  changes: { scale: Fraction; eaterIds: string[]; note: string | null },
): Promise<WeekPlanDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await changePlannedMeal({ path: { householdId, monday, mealId }, body: changes })).data
}

export async function placeMeal(monday: string, mealId: string, day: string, position: number): Promise<WeekPlanDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await placePlannedMeal({ path: { householdId, monday, mealId }, body: { day, position } })).data
}

export async function removeMeal(monday: string, mealId: string): Promise<WeekPlanDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await removePlannedMeal({ path: { householdId, monday, mealId } })).data
}

export async function skipMeal(monday: string, mealId: string, skipped: boolean, today: string): Promise<WeekPlanDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await skipPlannedMeal({ path: { householdId, monday, mealId }, body: { skipped, today } })).data
}

export async function addWeekToShopping(monday: string, mealIds: string[], leaveOutPantry: boolean): Promise<WeekAddedToShoppingListDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await addWeekToShoppingList({ path: { householdId, monday }, body: { mealIds, leaveOutPantry } })).data
}

export async function proposeMeals(
  monday: string,
  days: string[],
  today: string,
  without: string[],
  nights: ProposalNightRequest[],
  locked: ProposalLockRequest[],
  leftoversNights: number,
  preferences: ProposalPreferenceRequest[] = [],
  pantryFirst: ProposalPantryFirst = 'off',
): Promise<WeekProposalDetail> {
  const householdId = await useHouseholdStore().resolve()
  const kept = locked.length > 0 ? { locked } : {}
  const leftovers = leftoversNights > 0 ? { leftoversNights } : {}
  const wishes = preferences.length > 0 ? { preferences } : {}
  const pantry = pantryFirst === 'off' ? {} : { pantryFirst }
  return (await proposeWeek({ path: { householdId, monday }, body: { days, today, without, nights, ...kept, ...leftovers, ...wishes, ...pantry } })).data
}

export async function readWishes(monday: string, days: string[], text: string): Promise<WeekWishesDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await readWeekWishes({ path: { householdId, monday }, body: { days, text } })).data
}

export async function acceptProposal(monday: string, picks: ProposalPickRequest[]): Promise<WeekPlanDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await acceptWeekProposal({ path: { householdId, monday }, body: { picks } })).data
}

/** The first day on or after `from` the recipe is planned, or null. */
export async function loadNextPlanned(recipeId: string, from: string): Promise<string | null> {
  const householdId = await useHouseholdStore().resolve()
  return (await getRecipePlanned({ path: { householdId, recipeId }, query: { from } })).data.on ?? null
}

type AllergyMeal = { day: string; title: string; conflicts: { eaterName: string; food: string }[] }

/** One line per meal an add was refused for, after "Nothing was added."; null for any other failure. */
function buildAllergyLines(error: unknown) {
  if (!(error instanceof ApiProblem) || !error.type?.endsWith(':plan-has-allergy-conflict')) return null
  const meals = (error.body.meals as AllergyMeal[] | undefined) ?? []
  return [
    'Nothing was added.',
    ...meals.map((meal) => `${meal.title} on ${formatDayInWords(meal.day)}: ${meal.conflicts.map((c) => `${c.eaterName} is allergic to ${c.food}`).join(', ')}.`),
  ]
}

/** The words for a failure; a refusal for allergies is one line per meal, joined by a line break. */
export const getFailureMessage = (error: unknown) => {
  const lines = buildAllergyLines(error)
  if (lines) return lines.join('\n')
  const failure = toFailure(error)
  return failure.kind === 'unreachable' ? needsConnection : failure.message
}
