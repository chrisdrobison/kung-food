import {
  acceptCookbookShare,
  createCookbookShare,
  endCookbookShare,
  getPublicCookbookLink,
  getSharedCookbook,
  getSharedRecipe,
  leaveSharedCookbook,
  listCookbookShares,
  listSharedCookbooks,
  saveCopyOfSharedRecipe,
  setCookbookShareRole,
  setSharedCookbookOrder,
  takeRecipeOutOfSharedCookbook,
  turnOffPublicCookbookLink,
  turnOnPublicCookbookLink,
  updateSharedRecipe,
  type CookbookColour,
  type CookbookCoverDetail,
  type CookbookShareRole,
  type RecipeDetail,
  type RecipeListItem,
  type RecipeUpdate,
} from '@/api'
import type { SectionIds } from '@/features/cookbook/cookbookLayout'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { getOfflineEpoch } from '@/features/offline/offlineStore'
import { recipeFromApi } from '@/features/recipe/recipeFromApi'
import { keepMadeRecipe } from '@/features/recipe/recipeSource'
import { limitRequestTime } from '@/features/cookbook/cookbookSource'
import { announceRecipesChanged } from '@/features/recipe/recipesChange'
import type { Recipe } from '@/features/recipe/recipeModel'

export type ShareRole = CookbookShareRole

export interface CookbookShare {
  id: string
  role: ShareRole
  /** Set for a household that reads the cookbook. */
  householdName: string | null
  acceptedAt: string | null
  /** Set for a link not used yet. */
  expiresAt: string | null
}

export interface MadeLink {
  id: string
  token: string
}

export interface SharedCookbookSummary {
  id: string
  name: string
  recipeCount: number
  householdName: string
  colour: CookbookColour
  cover: CookbookCoverDetail | null
}

export interface SharedCookbookContents {
  id: string
  name: string
  description: string | null
  householdName: string
  role: ShareRole
  colour: CookbookColour
  cover: CookbookCoverDetail | null
  recipes: RecipeListItem[]
  sections: SectionIds[]
}

/** Loads a cookbook's shares from the server; nothing shared is kept on the device. */

export async function loadShares(cookbookId: string): Promise<CookbookShare[]> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await listCookbookShares({ path: { householdId, cookbookId } })
  return data.map((share) => ({
    id: share.id,
    role: share.role,
    householdName: share.householdName ?? null,
    acceptedAt: share.acceptedAt ?? null,
    expiresAt: share.expiresAt ?? null,
  }))
}

export async function makeLink(cookbookId: string, role: ShareRole): Promise<MadeLink> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await createCookbookShare({ path: { householdId, cookbookId }, body: { role } })
  return { id: data.id, token: data.token }
}

/** The address of a cookbook's public page, or null when it is off. */
export async function loadPublicPage(cookbookId: string): Promise<string | null> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await getPublicCookbookLink({ path: { householdId, cookbookId } })
  return data.path ?? null
}

export async function turnPublicPageOn(cookbookId: string): Promise<string> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await turnOnPublicCookbookLink({ path: { householdId, cookbookId } })
  return data.path!
}

export async function turnPublicPageOff(cookbookId: string): Promise<void> {
  const householdId = await useHouseholdStore().resolve()
  await turnOffPublicCookbookLink({ path: { householdId, cookbookId } })
}

export async function changeShareRole(cookbookId: string, shareId: string, role: ShareRole) {
  const householdId = await useHouseholdStore().resolve()
  await setCookbookShareRole({ path: { householdId, cookbookId, shareId }, body: { role } })
}

export async function endShare(cookbookId: string, shareId: string) {
  const householdId = await useHouseholdStore().resolve()
  await endCookbookShare({ path: { householdId, cookbookId, shareId } })
  announceRecipesChanged()
}

export async function acceptLink(token: string, householdId: string): Promise<{ id: string }> {
  const { data } = await acceptCookbookShare({ path: { householdId }, body: { token } })
  return { id: data.id }
}

export async function loadSharedCookbooks(): Promise<SharedCookbookSummary[]> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await listSharedCookbooks({ path: { householdId } })
  return data.map((item) => ({
    id: item.id,
    name: item.name,
    recipeCount: Number(item.recipeCount),
    householdName: item.householdName,
    colour: item.colour,
    cover: item.cover ?? null,
  }))
}

export async function loadSharedCookbook(cookbookId: string): Promise<SharedCookbookContents> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await getSharedCookbook({ ...limitRequestTime(), path: { householdId, cookbookId } })
  return {
    id: data.id,
    name: data.name,
    description: data.description ?? null,
    householdName: data.householdName,
    role: data.role,
    colour: data.colour,
    cover: data.cover ?? null,
    recipes: data.recipes,
    sections: data.sections,
  }
}

export async function saveSharedOrder(cookbookId: string, order: { recipeIds: string[]; sections: { id: string; recipeIds: string[] }[] }) {
  const householdId = await useHouseholdStore().resolve()
  await setSharedCookbookOrder({ ...limitRequestTime(), path: { householdId, cookbookId }, body: order })
}

export async function takeOutOfShared(cookbookId: string, recipeId: string) {
  const householdId = await useHouseholdStore().resolve()
  await takeRecipeOutOfSharedCookbook({ ...limitRequestTime(), path: { householdId, cookbookId, recipeId } })
}

export async function leaveShared(cookbookId: string) {
  const householdId = await useHouseholdStore().resolve()
  await leaveSharedCookbook({ path: { householdId, cookbookId } })
}

export async function loadSharedRecipe(cookbookId: string, recipeId: string): Promise<Recipe> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await getSharedRecipe({ path: { householdId, cookbookId, recipeId } })
  return recipeFromApi(data)
}

export async function loadSharedRecipeDetail(cookbookId: string, recipeId: string): Promise<RecipeDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await getSharedRecipe({ path: { householdId, cookbookId, recipeId } })).data
}

export async function saveSharedRecipe(cookbookId: string, recipeId: string, body: RecipeUpdate): Promise<RecipeDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await updateSharedRecipe({ path: { householdId, cookbookId, recipeId }, body })).data
}

/** Saves a copy of the shared recipe as a recipe of this household, kept on the device with its attribution. */
export async function saveCopyOf(cookbookId: string, recipeId: string): Promise<RecipeDetail> {
  const householdId = await useHouseholdStore().resolve()
  const since = getOfflineEpoch()
  const { data } = await saveCopyOfSharedRecipe({ path: { householdId, cookbookId, recipeId } })
  await keepMadeRecipe(data, since)
  return data
}
