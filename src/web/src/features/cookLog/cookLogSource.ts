import {
  changeCookLogEntry,
  deleteCookLogEntry,
  listCookLog,
  listEaters,
  recordCookLogEntry,
  type CookLogEntryChanges,
  type CookLogEntryDetail,
  type EaterDetail,
  type NewCookLogEntry,
} from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { toFailure, refreshRecipe } from '@/features/recipe/recipeSource'

export const needsConnection = 'Recording a cook needs a connection.'

export async function loadEaters(): Promise<EaterDetail[]> {
  const householdId = await useHouseholdStore().resolve()
  return (await listEaters({ path: { householdId } })).data
}

export async function loadCookLog(recipeId: string): Promise<CookLogEntryDetail[]> {
  const householdId = await useHouseholdStore().resolve()
  return (await listCookLog({ path: { householdId, recipeId } })).data
}

export async function recordCook(recipeId: string, body: NewCookLogEntry) {
  const householdId = await useHouseholdStore().resolve()
  return (await recordCookLogEntry({ path: { householdId, recipeId }, body })).data
}

export async function saveCookLogChange(recipeId: string, entryId: string, body: CookLogEntryChanges) {
  const householdId = await useHouseholdStore().resolve()
  return (await changeCookLogEntry({ path: { householdId, recipeId, entryId }, body })).data
}

export async function removeCookLogEntry(recipeId: string, entryId: string) {
  const householdId = await useHouseholdStore().resolve()
  await deleteCookLogEntry({ path: { householdId, recipeId, entryId } })
}

/** Reads the recipe again so the kept copy and the list carry the new summary. */
export const refreshSummary = async (recipeId: string) => (await refreshRecipe(recipeId)).cookLog ?? null

export const getFailureMessage = (error: unknown) => {
  const failure = toFailure(error)
  return failure.kind === 'unreachable' ? needsConnection : failure.message
}
