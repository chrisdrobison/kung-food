import {
  commentOnRecipe,
  commentOnSharedRecipe,
  deleteRecipeComment,
  deleteSharedRecipeComment,
  listRecipeComments,
  listSharedRecipeComments,
  type RecipeCommentItem,
  type RecipeConversation,
} from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'

export type { RecipeCommentItem, RecipeConversation }

// Nothing said about a recipe is kept on the device: every read goes to the server and none is written to the offline store.

export interface CommentSource {
  send(text: string): Promise<RecipeCommentItem>
  remove(commentId: string): Promise<void>
}

export async function loadSharedComments(cookbookId: string, recipeId: string): Promise<RecipeCommentItem[]> {
  const householdId = await useHouseholdStore().resolve()
  return (await listSharedRecipeComments({ path: { householdId, cookbookId, recipeId } })).data
}

export async function loadConversations(recipeId: string): Promise<RecipeConversation[]> {
  const householdId = await useHouseholdStore().resolve()
  return (await listRecipeComments({ path: { householdId, recipeId } })).data
}

export const sharedSource = (cookbookId: string, recipeId: string): CommentSource => ({
  async send(text) {
    const householdId = await useHouseholdStore().resolve()
    return (await commentOnSharedRecipe({ path: { householdId, cookbookId, recipeId }, body: { text } })).data
  },
  async remove(commentId) {
    const householdId = await useHouseholdStore().resolve()
    await deleteSharedRecipeComment({ path: { householdId, cookbookId, recipeId, commentId } })
  },
})

export const ownSource = (cookbookId: string, recipeId: string): CommentSource => ({
  async send(text) {
    const householdId = await useHouseholdStore().resolve()
    return (await commentOnRecipe({ path: { householdId, cookbookId, recipeId }, body: { text } })).data
  },
  async remove(commentId) {
    const householdId = await useHouseholdStore().resolve()
    await deleteRecipeComment({ path: { householdId, cookbookId, recipeId, commentId } })
  },
})
