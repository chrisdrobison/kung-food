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
