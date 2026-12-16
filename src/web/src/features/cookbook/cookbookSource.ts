import {
  addRecipeToCookbook,
  createCookbook,
  deleteCookbook,
  getCookbook,
  listCookbooks,
  listCookbooksOfRecipe,
  removeRecipeFromCookbook,
  setCookbookOrder,
  updateCookbook,
  type RecipeListItem,
} from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { type Failure } from '@/features/recipe/recipeSource'
import { announceRecipesChanged } from '@/features/recipe/recipesChange'

export const NAME_MAX_LENGTH = 80
export const DESCRIPTION_MAX_LENGTH = 500

export interface CookbookSummary {
  id: string
  name: string
  description: string | null
  recipeCount: number
}

export interface CookbookContents {
  id: string
  name: string
  description: string | null
  recipes: RecipeListItem[]
}

export interface RecipeCookbook {
  id: string
  name: string
}

// Cookbooks are read from the server each time and kept nowhere offline.
export const needsConnection = 'Cookbooks need a connection. Check your connection and try again.'

export const failureMessage = (failure: Failure) => (failure.kind === 'unreachable' ? needsConnection : failure.message)

export async function loadCookbooks(): Promise<CookbookSummary[]> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await listCookbooks({ path: { householdId } })
  return data.map((item) => ({
    id: item.id,
    name: item.name,
    description: item.description ?? null,
    recipeCount: Number(item.recipeCount),
  }))
}

export async function loadCookbook(cookbookId: string): Promise<CookbookContents> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await getCookbook({ path: { householdId, cookbookId } })
  return { id: data.id, name: data.name, description: data.description ?? null, recipes: data.recipes }
}

export async function createCookbookOf(name: string, description: string): Promise<CookbookSummary> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await createCookbook({ path: { householdId }, body: { name, description: description || null } })
  announceRecipesChanged()
  return { id: data.id, name: data.name, description: data.description ?? null, recipeCount: Number(data.recipeCount) }
}

export async function updateCookbookOf(cookbookId: string, name: string, description: string): Promise<CookbookSummary> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await updateCookbook({ path: { householdId, cookbookId }, body: { name, description: description || null } })
  announceRecipesChanged()
  return { id: data.id, name: data.name, description: data.description ?? null, recipeCount: Number(data.recipeCount) }
}

export async function deleteCookbookOf(cookbookId: string) {
  const householdId = await useHouseholdStore().resolve()
  await deleteCookbook({ path: { householdId, cookbookId } })
  announceRecipesChanged()
}

export async function addRecipeTo(cookbookId: string, recipeId: string) {
  const householdId = await useHouseholdStore().resolve()
  await addRecipeToCookbook({ path: { householdId, cookbookId, recipeId } })
  announceRecipesChanged()
}

export async function removeRecipeFrom(cookbookId: string, recipeId: string) {
  const householdId = await useHouseholdStore().resolve()
  await removeRecipeFromCookbook({ path: { householdId, cookbookId, recipeId } })
  announceRecipesChanged()
}

export async function saveOrder(cookbookId: string, recipeIds: string[]) {
  const householdId = await useHouseholdStore().resolve()
  await setCookbookOrder({ path: { householdId, cookbookId }, body: { recipeIds } })
}

export async function loadCookbooksOfRecipe(recipeId: string): Promise<RecipeCookbook[]> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await listCookbooksOfRecipe({ path: { householdId, recipeId } })
  return data.map((cookbook) => ({ id: cookbook.id, name: cookbook.name }))
}

export const recipeCount = (count: number) => `${count} ${count === 1 ? 'recipe' : 'recipes'}`
