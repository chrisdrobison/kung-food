import {
  acceptCookbookShare,
  createCookbookShare,
  endCookbookShare,
  getSharedCookbook,
  getSharedRecipe,
  leaveSharedCookbook,
  listCookbookShares,
  listSharedCookbooks,
  type RecipeListItem,
} from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { recipeFromApi } from '@/features/recipe/recipeFromApi'
import type { Recipe } from '@/features/recipe/recipeView'

export interface CookbookShare {
  id: string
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
}

export interface SharedCookbookContents {
  id: string
  name: string
  description: string | null
  householdName: string
  recipes: RecipeListItem[]
}

// Nothing shared is kept on the device: every read goes to the server and none is written to the offline store.

export async function loadShares(cookbookId: string): Promise<CookbookShare[]> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await listCookbookShares({ path: { householdId, cookbookId } })
  return data.map((share) => ({
    id: share.id,
    householdName: share.householdName ?? null,
    acceptedAt: share.acceptedAt ?? null,
    expiresAt: share.expiresAt ?? null,
  }))
}

export async function makeLink(cookbookId: string): Promise<MadeLink> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await createCookbookShare({ path: { householdId, cookbookId } })
  return { id: data.id, token: data.token }
}

export async function endShare(cookbookId: string, shareId: string) {
  const householdId = await useHouseholdStore().resolve()
  await endCookbookShare({ path: { householdId, cookbookId, shareId } })
}

export async function acceptLink(token: string): Promise<{ id: string }> {
  const householdId = await useHouseholdStore().resolve()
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
  }))
}

export async function loadSharedCookbook(cookbookId: string): Promise<SharedCookbookContents> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await getSharedCookbook({ path: { householdId, cookbookId } })
  return {
    id: data.id,
    name: data.name,
    description: data.description ?? null,
    householdName: data.householdName,
    recipes: data.recipes,
  }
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
