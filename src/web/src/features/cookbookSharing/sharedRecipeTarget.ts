import type { RecipeEditorTarget } from '@/features/recipe/editor/recipeEditorTarget'
import { loadSharedRecipeDetail, saveSharedRecipe } from './cookbookSharingSource'
import { formatEditingNotice } from './sharingText'

/** The recipe editor on a recipe of a cookbook another household shares: no photo, no tags, and Save and Cancel lead back to it. */
export const createSharedRecipeTarget = (cookbookId: string, householdName: string): RecipeEditorTarget => ({
  loadLatest: async (recipeId) => ({ data: await loadSharedRecipeDetail(cookbookId, recipeId), fromCache: false }),
  save: (recipeId, body) => saveSharedRecipe(cookbookId, recipeId, body),
  back: (recipeId) => ({ name: 'shared-recipe', params: { cookbookId, recipeId } }),
  own: false,
  notice: formatEditingNotice(householdName),
})
