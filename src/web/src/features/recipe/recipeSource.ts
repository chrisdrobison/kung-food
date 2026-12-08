import { ApiProblem, getRecipe, listRecipes, type RecipeDetail, type RecipeListItem } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { offlineEpoch, readOffline, writeOffline } from '@/features/offline/offlineStore'

export interface Loaded<T> {
  data: T
  fromCache: boolean
}

export interface Failure {
  kind: 'notFound' | 'problem' | 'unreachable'
  message: string
}

export function failureOf(error: unknown): Failure {
  if (error instanceof ApiProblem) {
    return {
      kind: error.status === 404 ? 'notFound' : 'problem',
      message: error.detail ?? 'Something went wrong. Try again.',
    }
  }
  return { kind: 'unreachable', message: 'Could not reach Kung Food. Check your connection and try again.' }
}

// A server that answered with a client error is not an outage: its answer is the answer.
const mayUseSavedCopy = (error: unknown) => !(error instanceof ApiProblem && error.status < 500)

async function fresh<T>(key: string, fetch: () => Promise<T>): Promise<Loaded<T>> {
  const since = offlineEpoch()
  try {
    const data = await fetch()
    await writeOffline(key, data, since)
    return { data, fromCache: false }
  } catch (error) {
    const saved = mayUseSavedCopy(error) ? await readOffline<T>(key) : undefined
    if (saved === undefined) throw error
    return { data: saved, fromCache: true }
  }
}

export async function loadRecipeList() {
  const householdId = await useHouseholdStore().resolve()
  return fresh<RecipeListItem[]>(`recipes:${householdId}`, async () => (await listRecipes({ path: { householdId } })).data)
}

export async function loadRecipe(recipeId: string) {
  const householdId = await useHouseholdStore().resolve()
  return fresh<RecipeDetail>(
    `recipe:${householdId}:${recipeId}`,
    async () => (await getRecipe({ path: { householdId, recipeId } })).data,
  )
}
