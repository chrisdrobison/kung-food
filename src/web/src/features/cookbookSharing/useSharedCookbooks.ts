import { ref, shallowRef } from 'vue'
import type { RecipeDetail } from '@/api'
import { type Failure, toFailure } from '@/features/recipe/recipeSource'
import type { Recipe } from '@/features/recipe/recipeModel'
import {
  type SharedCookbookContents,
  type SharedCookbookSummary,
  loadSharedCookbook,
  loadSharedCookbooks,
  loadSharedRecipe,
  loadSharedRecipeDetail,
} from './cookbookSharingSource'

function useRead<T>(load: () => Promise<T>) {
  const status = ref<'loading' | 'ready' | 'failed'>('loading')
  const data = shallowRef<T | null>(null)
  const failure = ref<Failure | null>(null)

  async function run() {
    status.value = 'loading'
    try {
      data.value = await load()
      status.value = 'ready'
    } catch (error) {
      failure.value = toFailure(error)
      status.value = 'failed'
    }
  }

  void run()
  return { status, data, failure, retry: run }
}

/** The cookbooks other households share with this one. Read from the server every time. */
export const useSharedCookbookList = () => useRead<SharedCookbookSummary[]>(loadSharedCookbooks)

export const useSharedCookbookRead = (cookbookId: string) => useRead<SharedCookbookContents>(() => loadSharedCookbook(cookbookId))

export const useSharedRecipeRead = (cookbookId: string, recipeId: string) => useRead<Recipe>(() => loadSharedRecipe(cookbookId, recipeId))

/** The recipe as the editor needs it, not as the page shows it. */
export const useSharedRecipeDetailRead = (cookbookId: string, recipeId: string) =>
  useRead<RecipeDetail>(() => loadSharedRecipeDetail(cookbookId, recipeId))
