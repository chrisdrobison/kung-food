import {
  addCookbookSection,
  addSuggestedCookbookSections,
  addSuggestedCookbookTags,
  addRecipeToCookbook,
  createCookbook,
  deleteCookbook,
  findCookbookDuplicates,
  getCookbook,
  listCookbooks,
  listCookbooksOfRecipe,
  removeCookbookSection,
  removeRecipeFromCookbook,
  renameCookbookSection,
  setCookbookOrder,
  suggestCookbookSections,
  suggestCookbookTags,
  setCookbookCover,
  setRecipesDifferent,
  updateCookbook,
  type CookbookColour,
  type CookbookCoverDetail,
  type CookbookDuplicateReason,
  type CookbookListItem,
  type RecipeListItem,
} from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { type Failure, refreshKeptRecipes } from '@/features/recipe/recipeSource'
import { announceRecipesChanged } from '@/features/recipe/recipesChange'
import type { SectionIds } from './cookbookLayout'

export const NAME_MAX_LENGTH = 80
export const DESCRIPTION_MAX_LENGTH = 500

export interface CookbookSummary {
  id: string
  name: string
  description: string | null
  recipeCount: number
  colour: CookbookColour
  /** The households that have accepted it, by name. */
  sharedWith: string[]
  /** The recipe its picture comes from; null when it is empty. */
  cover: CookbookCoverDetail | null
}

export interface CookbookContents {
  id: string
  name: string
  description: string | null
  recipes: RecipeListItem[]
  sections: SectionIds[]
}

export interface RecipeCookbook {
  id: string
  name: string
}

const REQUEST_TIME_LIMIT_MS = 20_000

/** Gives up a request that gets no answer, which would otherwise hold back every later change to the cookbook. */
export const limitRequestTime = () => ({ signal: AbortSignal.timeout(REQUEST_TIME_LIMIT_MS) })

// Cookbooks are read from the server each time and kept nowhere offline.
export const needsConnection = 'Cookbooks need a connection. Check your connection and try again.'

export const getFailureMessage = (failure: Failure) => (failure.kind === 'unreachable' ? needsConnection : failure.message)

const readSummary = (item: CookbookListItem): CookbookSummary => ({
  id: item.id,
  name: item.name,
  description: item.description ?? null,
  recipeCount: Number(item.recipeCount),
  colour: item.colour,
  sharedWith: item.sharedWith ?? [],
  cover: item.cover ?? null,
})

export async function loadCookbooks(): Promise<CookbookSummary[]> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await listCookbooks({ path: { householdId } })
  return data.map(readSummary)
}

export async function loadCookbook(cookbookId: string): Promise<CookbookContents> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await getCookbook({ ...limitRequestTime(), path: { householdId, cookbookId } })
  return { id: data.id, name: data.name, description: data.description ?? null, recipes: data.recipes, sections: data.sections }
}

export async function createNamedCookbook(name: string, description: string): Promise<CookbookSummary> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await createCookbook({ path: { householdId }, body: { name, description: description || null } })
  announceRecipesChanged()
  return readSummary(data)
}

/** Saves the name, the description and, when given, the colour; without one the colour stays. */
export async function updateCookbookOf(cookbookId: string, name: string, description: string, colour?: CookbookColour): Promise<CookbookSummary> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await updateCookbook({ path: { householdId, cookbookId }, body: { name, description: description || null, colour } })
  announceRecipesChanged()
  return readSummary(data)
}

/** Chooses the recipe whose picture the cookbook shows; null goes back to the first with a photo. */
export async function setCoverOf(cookbookId: string, recipeId: string | null) {
  const householdId = await useHouseholdStore().resolve()
  await setCookbookCover({ ...limitRequestTime(), path: { householdId, cookbookId }, body: { recipeId } })
  announceRecipesChanged()
}

/** Remembers, or forgets, that these recipes are not the same dish. */
export async function setDifferentIn(cookbookId: string, recipeIds: string[], different: boolean) {
  const householdId = await useHouseholdStore().resolve()
  await setRecipesDifferent({ ...limitRequestTime(), path: { householdId, cookbookId }, body: { recipeIds, different } })
}

export const formatSharedWith = (names: readonly string[]): string | null => {
  const [first, second, ...rest] = names
  if (first === undefined) return null
  if (second === undefined) return `Shared with ${first}`
  return rest.length === 0 ? `Shared with ${first} and ${second}` : `Shared with ${first} and ${rest.length + 1} others`
}

export async function deleteCookbookOf(cookbookId: string) {
  const householdId = await useHouseholdStore().resolve()
  await deleteCookbook({ path: { householdId, cookbookId } })
  announceRecipesChanged()
}

export async function addRecipeTo(cookbookId: string, recipeId: string) {
  const householdId = await useHouseholdStore().resolve()
  await addRecipeToCookbook({ ...limitRequestTime(), path: { householdId, cookbookId, recipeId } })
  announceRecipesChanged()
}

export async function removeRecipeFrom(cookbookId: string, recipeId: string) {
  const householdId = await useHouseholdStore().resolve()
  await removeRecipeFromCookbook({ ...limitRequestTime(), path: { householdId, cookbookId, recipeId } })
  announceRecipesChanged()
}

export async function saveOrder(cookbookId: string, order: { recipeIds: string[]; sections: { id: string; recipeIds: string[] }[] }) {
  const householdId = await useHouseholdStore().resolve()
  await setCookbookOrder({ ...limitRequestTime(), path: { householdId, cookbookId }, body: order })
  announceRecipesChanged()
}

export async function addSectionTo(cookbookId: string, name: string): Promise<SectionIds> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await addCookbookSection({ ...limitRequestTime(), path: { householdId, cookbookId }, body: { name } })
  return { id: data.id, name: data.name, recipeIds: data.recipeIds }
}

export async function renameSectionOf(cookbookId: string, sectionId: string, name: string): Promise<SectionIds> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await renameCookbookSection({ ...limitRequestTime(), path: { householdId, cookbookId, sectionId }, body: { name } })
  return { id: data.id, name: data.name, recipeIds: data.recipeIds }
}

export async function removeSectionFrom(cookbookId: string, sectionId: string) {
  const householdId = await useHouseholdStore().resolve()
  await removeCookbookSection({ ...limitRequestTime(), path: { householdId, cookbookId, sectionId } })
  announceRecipesChanged()
}

/** Recipes to put in one section: a section the cookbook has (`sectionId`) or a new one (null). */
export interface SuggestedSection {
  sectionId: string | null
  name: string
  recipeIds: string[]
}

export async function suggestSectionsFor(cookbookId: string): Promise<SuggestedSection[]> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await suggestCookbookSections({ path: { householdId, cookbookId } })
  return data.sections.map((section) => ({ sectionId: section.sectionId ?? null, name: section.name ?? '', recipeIds: section.recipeIds ?? [] }))
}

/** The cookbook's sections as they are after the recipes were put in. */
export async function addSuggestedSectionsTo(cookbookId: string, sections: SuggestedSection[]): Promise<SectionIds[]> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await addSuggestedCookbookSections({ ...limitRequestTime(), path: { householdId, cookbookId }, body: { sections } })
  announceRecipesChanged()
  return data.map((section) => ({ id: section.id, name: section.name, recipeIds: section.recipeIds }))
}

/** A tag to put on recipes of a cookbook. */
export interface AcceptedTag {
  label: string
  recipeIds: string[]
}

/** A tag suggested for recipes of a cookbook; `isNew` when the household has no recipe with it. */
export interface SuggestedTag {
  label: string
  isNew: boolean
  recipes: { id: string; title: string }[]
}

export async function suggestTagsFor(cookbookId: string): Promise<SuggestedTag[]> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await suggestCookbookTags({ path: { householdId, cookbookId } })
  return data.tags.map((tag) => ({ label: tag.label, isNew: tag.isNew, recipes: tag.recipes.map((recipe) => ({ id: recipe.id, title: recipe.title })) }))
}

/** Puts the tags on the recipes, then reads them again for the copies kept for offline use and for what counts tags. */
export async function addSuggestedTagsTo(cookbookId: string, tags: AcceptedTag[]): Promise<void> {
  const householdId = await useHouseholdStore().resolve()
  await addSuggestedCookbookTags({ ...limitRequestTime(), path: { householdId, cookbookId }, body: { tags } })
  try {
    await refreshKeptRecipes(tags.flatMap((tag) => tag.recipeIds))
  } catch {
    // The tags are saved; the copies are read again the next time they are loaded.
  }
}

/** Recipes of the cookbook that look like the same dish, in the cookbook's order, with why. */
export interface DuplicateGroup {
  recipeIds: string[]
  reasons: CookbookDuplicateReason[]
}

export const duplicateReasonWords: Record<CookbookDuplicateReason, string> = {
  SameSource: 'Saved from the same page',
  MatchingNames: 'Matching names',
  SimilarContent: 'Similar names and ingredients',
}

export async function findDuplicatesIn(cookbookId: string): Promise<DuplicateGroup[]> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await findCookbookDuplicates({ path: { householdId, cookbookId } })
  return data.groups.map((group) => ({ recipeIds: group.recipeIds, reasons: group.reasons }))
}

export async function loadCookbooksOfRecipe(recipeId: string): Promise<RecipeCookbook[]> {
  const householdId = await useHouseholdStore().resolve()
  const { data } = await listCookbooksOfRecipe({ path: { householdId, recipeId } })
  return data.map((cookbook) => ({ id: cookbook.id, name: cookbook.name }))
}

export const formatRecipeCount = (count: number) => `${count} ${count === 1 ? 'recipe' : 'recipes'}`
