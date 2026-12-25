import { reactive } from 'vue'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { toFailure } from '@/features/recipe/recipeSource'
import type { RecipeListItem } from '@/api'
import { useAppToast } from '@/ui/useAppToast'
import { saveCopyOf } from './cookbookSharingSource'
import { formatSavedNotice } from './sharingText'

/** Saves copies of a shared cookbook's recipes and keeps which each has, one save at a time for a recipe. */
export function useSavingCopies(cookbookId: string, recipes: () => RecipeListItem[]) {
  const toast = useAppToast()
  const made = reactive(new Map<string, string>())
  const saving = reactive(new Set<string>())

  const findCopy = (recipeId: string) => made.get(recipeId) ?? recipes().find((recipe) => recipe.id === recipeId)?.shared?.savedAs ?? null
  const isSaving = (recipeId: string) => saving.has(recipeId)

  /** The new copy's id, or null when a save is already under way or it failed, which a toast says. */
  async function save(recipe: { id: string; title: string }): Promise<string | null> {
    if (saving.has(recipe.id)) return null
    saving.add(recipe.id)
    try {
      const copy = await saveCopyOf(cookbookId, recipe.id)
      made.set(recipe.id, copy.id)
      toast.say(formatSavedNotice(recipe.title))
      return copy.id
    } catch (error) {
      toast.fail(getFailureMessage(toFailure(error)))
      return null
    } finally {
      saving.delete(recipe.id)
    }
  }

  return { findCopy, isSaving, save }
}
