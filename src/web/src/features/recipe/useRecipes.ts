import { ref, shallowRef } from 'vue'
import type { RecipeListItem } from '@/api'
import { recipeFromApi } from './recipeFromApi'
import { type Failure, type Loaded, failureOf, loadRecipe, loadRecipeList } from './recipeSource'
import type { Recipe } from './recipeView'

function useLoaded<T, R>(load: () => Promise<Loaded<T>>, map: (data: T) => R) {
  const status = ref<'loading' | 'ready' | 'failed'>('loading')
  const data = shallowRef<R | null>(null)
  const failure = ref<Failure | null>(null)
  const fromCache = ref(false)

  async function run() {
    status.value = 'loading'
    try {
      const loaded = await load()
      data.value = map(loaded.data)
      fromCache.value = loaded.fromCache
      status.value = 'ready'
    } catch (error) {
      failure.value = failureOf(error)
      status.value = 'failed'
    }
  }

  void run()
  return { status, data, failure, fromCache, retry: run }
}

/** The household's recipes, in the order the API gives them. */
export const useRecipeList = () => useLoaded<RecipeListItem[], RecipeListItem[]>(loadRecipeList, (items) => items)

export const useRecipe = (recipeId: string) =>
  useLoaded(() => loadRecipe(recipeId), (detail): Recipe => recipeFromApi(detail))
