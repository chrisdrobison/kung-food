import type { RecipeListItem } from '@/api'

export interface CookbookSection {
  id: string
  name: string
  recipes: RecipeListItem[]
}

/** A cookbook's recipes as it holds them: those in no section, then each section with its own. */
export interface CookbookLayout {
  loose: RecipeListItem[]
  sections: CookbookSection[]
}

/** The list id of the recipes in no section, as a drag and drop names it. */
export const LOOSE = 'none'

export interface SectionIds {
  id: string
  name: string
  recipeIds: string[]
}

export function buildLayout(recipes: RecipeListItem[], sections: SectionIds[]): CookbookLayout {
  const byId = new Map(recipes.map((recipe) => [recipe.id, recipe]))
  const sectioned = new Set(sections.flatMap((section) => section.recipeIds))
  return {
    loose: recipes.filter((recipe) => !sectioned.has(recipe.id)),
    sections: sections.map((section) => ({
      id: section.id,
      name: section.name,
      recipes: section.recipeIds.flatMap((id) => byId.get(id) ?? []),
    })),
  }
}

export const cloneLayout = (layout: CookbookLayout): CookbookLayout => ({
  loose: [...layout.loose],
  sections: layout.sections.map((section) => ({ ...section, recipes: [...section.recipes] })),
})

export const flatten = (layout: CookbookLayout): RecipeListItem[] => [...layout.loose, ...layout.sections.flatMap((section) => section.recipes)]

/** What the server's order endpoint takes. */
export const buildOrderRequest = (layout: CookbookLayout) => ({
  recipeIds: layout.loose.map((recipe) => recipe.id),
  sections: layout.sections.map((section) => ({ id: section.id, recipeIds: section.recipes.map((recipe) => recipe.id) })),
})

/** The recipe at the end of the chosen section, or of those in no section for null. Null when it is not in the cookbook. */
export function moveToSection(layout: CookbookLayout, recipeId: string, sectionId: string | null): CookbookLayout | null {
  const recipe = flatten(layout).find((r) => r.id === recipeId)
  if (!recipe || (sectionId !== null && !layout.sections.some((section) => section.id === sectionId))) return null
  const next = cloneLayout(layout)
  next.loose = next.loose.filter((r) => r.id !== recipeId)
  for (const section of next.sections) section.recipes = section.recipes.filter((r) => r.id !== recipeId)
  const target = sectionId === null ? next.loose : next.sections.find((section) => section.id === sectionId)!.recipes
  target.push(recipe)
  return next
}

export const findSectionId = (layout: CookbookLayout, recipeId: string) =>
  layout.sections.find((section) => section.recipes.some((recipe) => recipe.id === recipeId)) ?? null

/** Where a move left something in its list: the ids before it and after it, nearest first. */
export interface Neighbours {
  before: string[]
  after: string[]
}

/** Where a move left a recipe: the list it was moved to (`LOOSE` or a section's id), null when it stayed in its own, and its neighbours there. */
export interface RecipeSpot extends Neighbours {
  list: string | null
}

export function findNeighbours(list: { id: string }[], id: string): Neighbours {
  const ids = list.map((item) => item.id)
  const at = ids.indexOf(id)
  return { before: ids.slice(0, at).reverse(), after: ids.slice(at + 1) }
}

/** Puts the item after the nearest earlier neighbour the list still has, else before the nearest later one, else last. */
function insertAmongNeighbours<T extends { id: string }>(list: T[], item: T, { before, after }: Neighbours) {
  const findPlace = (id: string) => list.findIndex((other) => other.id === id)
  const earlier = before.map(findPlace).find((at) => at >= 0)
  const later = after.map(findPlace).find((at) => at >= 0)
  list.splice(earlier === undefined ? (later ?? list.length) : earlier + 1, 0, item)
}

const findListId = (layout: CookbookLayout, recipeId: string) => findSectionId(layout, recipeId)?.id ?? LOOSE

/** Where a move that turned one layout into the other left the recipe. */
export function findRecipeSpot(from: CookbookLayout, to: CookbookLayout, recipeId: string): RecipeSpot {
  const list = findListId(to, recipeId)
  const neighbours = findNeighbours(findSectionId(to, recipeId)?.recipes ?? to.loose, recipeId)
  return { list: list === findListId(from, recipeId) ? null : list, ...neighbours }
}

/** The recipe moved to the spot. Null when the recipe or the list it was moved to is gone. */
export function placeRecipeAt(layout: CookbookLayout, recipeId: string, spot: RecipeSpot): CookbookLayout | null {
  const listId = spot.list ?? findListId(layout, recipeId)
  const next = moveToSection(layout, recipeId, listId === LOOSE ? null : listId)
  if (!next) return null
  const list = listId === LOOSE ? next.loose : next.sections.find((section) => section.id === listId)!.recipes
  insertAmongNeighbours(list, list.pop()!, spot)
  return next
}

/** The section moved among the neighbours it was put between. Null when it is gone. */
export function placeSectionAt(layout: CookbookLayout, sectionId: string, spot: Neighbours): CookbookLayout | null {
  const next = cloneLayout(layout)
  const at = next.sections.findIndex((section) => section.id === sectionId)
  if (at < 0) return null
  insertAmongNeighbours(next.sections, next.sections.splice(at, 1)[0]!, spot)
  return next
}
