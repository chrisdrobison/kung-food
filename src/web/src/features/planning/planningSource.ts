import {
  ApiProblem,
  addPlannedMeal,
  acceptWeekProposal,
  addWeekToShoppingList,
  changePlannedMeal,
  getRecipePlanned,
  getWeekPlan,
  placePlannedMeal,
  previewWeekOnShoppingList,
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
import { getOfflineEpoch, writeOffline } from '@/features/offline/offlineStore'
import { loadFreshOrSaved, toFailure } from '@/features/recipe/recipeSource'
import { formatDayInWords } from './weekDates'

export const needsConnection = 'The week plan needs a connection.'

const buildWeekKey = (householdId: string, monday: string) => `plan:${householdId}:${monday}`

/** Asks for a week of the household in use and keeps the answer on this device for offline reading. */
async function askForWeek<T>(monday: string, ask: (householdId: string) => Promise<T>, readPlan: (answer: T) => WeekPlanDetail) {
  const householdId = await useHouseholdStore().resolve()
  const since = getOfflineEpoch()
  const answer = await ask(householdId)
  await writeOffline(buildWeekKey(householdId, monday), readPlan(answer), since)
  return answer
}

const askForPlan = (monday: string, ask: (householdId: string) => Promise<{ data: WeekPlanDetail }>) =>
  askForWeek(monday, async (householdId) => (await ask(householdId)).data, (week) => week)

export const loadWeek = (monday: string, signal?: AbortSignal): Promise<WeekPlanDetail> =>
  askForPlan(monday, (householdId) => getWeekPlan({ path: { householdId, monday }, signal }))

/** A week as the server has it, or as kept on this device when the server cannot be reached or fails. */
export async function readWeek(monday: string) {
  const householdId = await useHouseholdStore().resolve()
  return loadFreshOrSaved<WeekPlanDetail>(buildWeekKey(householdId, monday), async () => (await getWeekPlan({ path: { householdId, monday } })).data)
}

export const addMeal = (monday: string, meal: NewPlannedMeal): Promise<WeekPlanDetail> =>
  askForPlan(monday, (householdId) => addPlannedMeal({ path: { householdId, monday }, body: meal }))

export const changeMeal = (monday: string, mealId: string, changes: { scale: Fraction; eaterIds: string[]; note: string | null }): Promise<WeekPlanDetail> =>
  askForPlan(monday, (householdId) => changePlannedMeal({ path: { householdId, monday, mealId }, body: changes }))

export const placeMeal = (monday: string, mealId: string, day: string, position: number): Promise<WeekPlanDetail> =>
  askForPlan(monday, (householdId) => placePlannedMeal({ path: { householdId, monday, mealId }, body: { day, position } }))

export const removeMeal = (monday: string, mealId: string): Promise<WeekPlanDetail> =>
  askForPlan(monday, (householdId) => removePlannedMeal({ path: { householdId, monday, mealId } }))

export const skipMeal = (monday: string, mealId: string, skipped: boolean, today: string): Promise<WeekPlanDetail> =>
  askForPlan(monday, (householdId) => skipPlannedMeal({ path: { householdId, monday, mealId }, body: { skipped, today } }))

export const addWeekToShopping = (monday: string, mealIds: string[], leaveOutPantry: boolean, leftOut: string[]): Promise<WeekAddedToShoppingListDetail> =>
  askForWeek(
    monday,
    async (householdId) => (await addWeekToShoppingList({ path: { householdId, monday }, body: { mealIds, leaveOutPantry, leftOut } })).data,
    (added) => added.week,
  )

/** The list as it would be with these meals, and then the held recipe, on it. Changes nothing. */
export async function previewShopping(monday: string, mealIds: string[], leaveOutPantry: boolean, recipeId: string | null = null) {
  const householdId = await useHouseholdStore().resolve()
  return (await previewWeekOnShoppingList({ path: { householdId, monday }, body: { mealIds, leaveOutPantry, ...(recipeId ? { recipeId } : {}) } })).data
}

export type ShoppingPreview = Awaited<ReturnType<typeof previewShopping>>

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

export const acceptProposal = (monday: string, picks: ProposalPickRequest[]): Promise<WeekPlanDetail> =>
  askForPlan(monday, (householdId) => acceptWeekProposal({ path: { householdId, monday }, body: { picks } }))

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
