import { ref, shallowRef, watch, type Ref } from 'vue'
import type { RecipeListItem } from '@/api'
import { type Failure, toFailure, searchRecipeList } from './recipeSource'

/** Asks for the recipes matching the text. Asking again cancels the earlier question, and only the newest answer is kept. */
export function useRecipeSearch(text: Ref<string>) {
  const results = shallowRef<RecipeListItem[] | null>(null)
  const searching = ref(false)
  const fromDevice = ref(false)
  const failure = ref<Failure | null>(null)
  let latest = 0
  let pending: AbortController | undefined

  async function ask() {
    const value = text.value
    pending?.abort()
    const mine = ++latest
    if (!value) {
      results.value = null
      searching.value = false
      fromDevice.value = false
      failure.value = null
      return
    }

    searching.value = true
    pending = new AbortController()
    try {
      const found = await searchRecipeList(value, pending.signal)
      if (mine !== latest) return
      results.value = found.data
      fromDevice.value = found.fromDevice
      failure.value = null
    } catch (error) {
      if (mine !== latest) return
      results.value = null
      failure.value = toFailure(error)
    } finally {
      if (mine === latest) searching.value = false
    }
  }

  watch(text, ask, { immediate: true })

  return { results, searching, fromDevice, failure, refresh: ask }
}
