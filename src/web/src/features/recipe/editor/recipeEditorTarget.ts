import type { RouteLocationRaw } from 'vue-router'
import type { RecipeDetail, RecipeUpdate } from '@/api'
import { type LoadedCopy, loadRecipe, saveRecipeChanges } from '../recipeSource'

/** Where an existing recipe is loaded from and saved to, and where Save and Cancel lead. The household's own recipe by default. */
export interface RecipeEditorTarget {
  loadLatest: (recipeId: string) => Promise<LoadedCopy<RecipeDetail>>
  save: (recipeId: string, body: RecipeUpdate) => Promise<RecipeDetail>
  /** Where Cancel and a finished Save go. */
  back: (recipeId: string) => RouteLocationRaw
  /** False for a recipe the household does not own: no photo and no tags. */
  own: boolean
  /** A line under the heading. */
  notice?: string
}

export const ownRecipeTarget: RecipeEditorTarget = {
  loadLatest: loadRecipe,
  save: saveRecipeChanges,
  back: (recipeId) => ({ name: 'recipe', params: { recipeId } }),
  own: true,
}
