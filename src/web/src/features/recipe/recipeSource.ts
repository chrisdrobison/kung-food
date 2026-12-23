import {
  ApiProblem,
  createRecipe,
  deleteRecipe,
  deleteRecipePhoto,
  getRecipe,
  listRecipeVersionChanges,
  listRecipeVersions,
  listRecipeTags,
  listRecipes,
  putRecipePhoto,
  renameRecipeTag,
  restoreRecipeVersion,
  updateRecipe,
  type NewRecipe,
  type RecipeDetail,
  type RecipeListItem,
  type RecipeUpdate,
} from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { getOfflineEpoch, readOffline, readOfflineWithPrefix, removeOffline, writeOffline } from '@/features/offline/offlineStore'
import { searchKept } from './keptSearch'
import { announceRecipesChanged } from './recipesChange'
import { countTags, renameTagIn, buildTagKey, type TagCount } from './tags'
import { recipeFromApi } from './recipeFromApi'
import { listTimeFacts } from './servings'

export interface LoadedCopy<T> {
  data: T
  fromCache: boolean
}

export interface Failure {
  kind: 'notFound' | 'problem' | 'unreachable'
  message: string
}

export function toFailure(error: unknown): Failure {
  if (error instanceof ApiProblem) {
    return {
      kind: error.status === 404 ? 'notFound' : 'problem',
      message: error.detail ?? 'Something went wrong. Try again.',
    }
  }
  return { kind: 'unreachable', message: 'Could not reach Kung Food. Check your connection and try again.' }
}

/** Whether a failed read may fall back to the saved copy: not after a client error. */
const mayUseSavedCopy = (error: unknown) => !(error instanceof ApiProblem && error.status < 500)

/** Reads from the server and keeps the answer on this device; when the server cannot be reached or fails, the kept copy. */
export async function loadFreshOrSaved<T>(key: string, fetch: () => Promise<T>): Promise<LoadedCopy<T>> {
  const since = getOfflineEpoch()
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
  return loadFreshOrSaved<RecipeListItem[]>(`recipes:${householdId}`, async () => (await listRecipes({ path: { householdId } })).data)
}

/** The recipe list kept on this device, without asking the server. */
export async function readKeptRecipeList(): Promise<RecipeListItem[] | undefined> {
  const householdId = await useHouseholdStore().getKnownHouseholdId()
  return householdId ? readOffline<RecipeListItem[]>(`recipes:${householdId}`) : undefined
}

/** The household's tags with their counts. When the server cannot answer, the tags of the saved list are counted; null when there is none. */
export async function loadRecipeTags(): Promise<TagCount[] | null> {
  try {
    const householdId = await useHouseholdStore().resolve()
    return (await listRecipeTags({ path: { householdId } })).data.map((tag) => ({ label: tag.label, count: Number(tag.count) }))
  } catch (error) {
    if (!mayUseSavedCopy(error)) return null
    const householdId = await useHouseholdStore().getKnownHouseholdId()
    const list = householdId ? await readOffline<RecipeListItem[]>(`recipes:${householdId}`) : undefined
    return list ? countTags(list) : null
  }
}

export interface Searched {
  data: RecipeListItem[]
  /** True when the server could not be asked and the recipes kept on this device were searched instead. */
  fromDevice: boolean
}

export async function searchRecipeList(text: string, signal?: AbortSignal): Promise<Searched> {
  const householdId = await useHouseholdStore().resolve()
  try {
    const { data } = await listRecipes({ path: { householdId }, query: { q: text }, signal })
    return { data, fromDevice: false }
  } catch (error) {
    if (signal?.aborted || !mayUseSavedCopy(error)) throw error
    const list = (await readOffline<RecipeListItem[]>(`recipes:${householdId}`)) ?? []
    const details = await readOfflineWithPrefix<RecipeDetail>(`recipe:${householdId}:`)
    return { data: searchKept(list, details, text), fromDevice: true }
  }
}

const compareByTitle = (a: RecipeListItem, b: RecipeListItem) => a.title.localeCompare(b.title, undefined, { sensitivity: 'base' })

/** Writes the saved recipe to the offline copies of it and of the list. */
async function keepSaved(householdId: string, detail: RecipeDetail, since: number) {
  await writeOffline(`recipe:${householdId}:${detail.id}`, detail, since)
  const list = await readOffline<RecipeListItem[]>(`recipes:${householdId}`)
  if (!list) return
  const before = list.find((r) => r.id === detail.id)
  const shown = listTimeFacts(recipeFromApi(detail)).find((fact) => fact.key === 'total')?.minutes
  const item: RecipeListItem = {
    id: detail.id,
    title: detail.title,
    createdAt: detail.createdAt,
    tags: detail.tags ?? [],
    ...(detail.photo ? { photo: detail.photo } : {}),
    ...(detail.cookLog ? { lastCookedOn: detail.cookLog.lastCookedOn } : {}),
    ...(shown === undefined ? {} : { totalMinutes: shown }),
    ...(before?.verdicts ? { verdicts: before.verdicts } : {}),
    ...(before?.cookbookIds ? { cookbookIds: before.cookbookIds } : {}),
  }
  await writeOffline(`recipes:${householdId}`, [...list.filter((r) => r.id !== detail.id), item].sort(compareByTitle), since)
}

export async function deleteRecipeOf(recipeId: string) {
  const householdId = await useHouseholdStore().resolve()
  await deleteRecipe({ path: { householdId, recipeId } })
  announceRecipesChanged()
}

/** Drops the recipe from the copies kept for offline use, after the server removed it. */
export async function forgetRecipe(recipeId: string) {
  const householdId = await useHouseholdStore().resolve()
  const since = getOfflineEpoch()
  await removeOffline(`recipe:${householdId}:${recipeId}`, since)
  const list = await readOffline<RecipeListItem[]>(`recipes:${householdId}`)
  if (list) await writeOffline(`recipes:${householdId}`, list.filter((r) => r.id !== recipeId), since)
}

export async function saveNewRecipe(body: NewRecipe) {
  const householdId = await useHouseholdStore().resolve()
  const since = getOfflineEpoch()
  const { data } = await createRecipe({ path: { householdId }, body })
  await keepMadeRecipe(data, since)
  return data
}

/** Keeps a recipe that was made for the household by another route, such as a copy of a shared recipe, as a saved one is. */
export async function keepMadeRecipe(detail: RecipeDetail, since: number) {
  const householdId = await useHouseholdStore().resolve()
  await keepSaved(householdId, detail, since)
  announceRecipesChanged()
}

export async function saveRecipeChanges(recipeId: string, body: RecipeUpdate) {
  const householdId = await useHouseholdStore().resolve()
  const since = getOfflineEpoch()
  const { data } = await updateRecipe({ path: { householdId, recipeId }, body })
  await keepSaved(householdId, data, since)
  announceRecipesChanged()
  return data
}

export async function loadRecipe(recipeId: string) {
  const householdId = await useHouseholdStore().resolve()
  return loadFreshOrSaved<RecipeDetail>(
    `recipe:${householdId}:${recipeId}`,
    async () => (await getRecipe({ path: { householdId, recipeId } })).data,
  )
}

/** Loads a recipe's versions from the server; history is not kept offline. */
export async function loadVersions(recipeId: string) {
  const householdId = await useHouseholdStore().resolve()
  return (await listRecipeVersions({ path: { householdId, recipeId } })).data
}

export async function loadVersionChanges(recipeId: string, version: number, since: number) {
  const householdId = await useHouseholdStore().resolve()
  return (await listRecipeVersionChanges({ path: { householdId, recipeId, version }, query: { since } })).data
}

export async function restoreVersion(recipeId: string, version: number, currentVersion: number) {
  const householdId = await useHouseholdStore().resolve()
  const since = getOfflineEpoch()
  const { data } = await restoreRecipeVersion({ path: { householdId, recipeId, version }, body: { version: currentVersion } })
  await keepSaved(householdId, data, since)
  announceRecipesChanged()
  return data
}

/** Reads the recipe again, keeping the offline copy of it and of the list current; the photo is in the answer. */
export async function refreshRecipe(recipeId: string) {
  const householdId = await useHouseholdStore().resolve()
  const since = getOfflineEpoch()
  const { data } = await getRecipe({ path: { householdId, recipeId } })
  await keepSaved(householdId, data, since)
  return data
}

/** Sends a held photo change once the recipe is saved; the offline copy is refreshed on a best-effort basis. */
export async function sendRecipePhotoChange(recipeId: string, change: { file: File } | { remove: true }) {
  const householdId = await useHouseholdStore().resolve()
  if ('file' in change) await putRecipePhoto({ path: { householdId, recipeId }, body: { file: change.file } })
  else await deleteRecipePhoto({ path: { householdId, recipeId } })
  try {
    await refreshRecipe(recipeId)
  } catch {
    // The photo is sent; the recipe page reads it again.
  }
}

/** Reads the household's list and the kept copies of these recipes again from the server, after their tags were changed there. */
export async function refreshKeptRecipes(recipeIds: readonly string[]) {
  const householdId = await useHouseholdStore().resolve()
  await loadRecipeList()
  for (const id of new Set(recipeIds)) if ((await readOffline(`recipe:${householdId}:${id}`)) !== undefined) await refreshRecipe(id)
  announceRecipesChanged()
}

/** Renames a tag of the household on the server, then in the copies kept for offline use. */
export async function renameTag(from: string, to: string): Promise<TagCount> {
  const householdId = await useHouseholdStore().resolve()
  const since = getOfflineEpoch()
  const { data } = await renameRecipeTag({ path: { householdId }, body: { from, to } })
  const fromKey = buildTagKey(from)
  const list = await readOffline<RecipeListItem[]>(`recipes:${householdId}`)
  if (list)
    await writeOffline(`recipes:${householdId}`, list.map((r) => ({ ...r, tags: renameTagIn(r.tags, fromKey, data.label) })), since)
  for (const detail of await readOfflineWithPrefix<RecipeDetail>(`recipe:${householdId}:`))
    await writeOffline(`recipe:${householdId}:${detail.id}`, { ...detail, tags: renameTagIn(detail.tags, fromKey, data.label) }, since)
  announceRecipesChanged()
  return { label: data.label, count: Number(data.count) }
}
