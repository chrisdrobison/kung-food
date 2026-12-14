import { ref, shallowRef, watch, type Ref } from 'vue'
import type { RecipeListItem } from '@/api'
import { type Failure, failureOf, searchRecipeList } from './recipeSource'

/** Asks for the recipes matching the text, holding every tag and, when one is given, in the cookbook. Asking again cancels the earlier question, and only the newest answer is kept. */
export function useRecipeSearch(text: Ref<string>, tags: Ref<readonly string[]>, cookbookId: Ref<string | null> = ref(null)) {
  const results = shallowRef<RecipeListItem[] | null>(null)
  const searching = ref(false)
  const fromDevice = ref(false)
  const failure = ref<Failure | null>(null)
  let latest = 0
  let pending: AbortController | undefined

  watch(
    () => [text.value, tags.value.join('\n'), cookbookId.value] as const,
    async ([value]) => {
      pending?.abort()
      const mine = ++latest
      if (!value && tags.value.length === 0 && !cookbookId.value) {
        results.value = null
        searching.value = false
        fromDevice.value = false
        failure.value = null
        return
      }

      searching.value = true
      pending = new AbortController()
      try {
        const found = await searchRecipeList(value, tags.value, cookbookId.value, pending.signal)
        if (mine !== latest) return
        results.value = found.data
        fromDevice.value = found.fromDevice
        failure.value = null
      } catch (error) {
        if (mine !== latest) return
        results.value = null
        failure.value = failureOf(error)
      } finally {
        if (mine === latest) searching.value = false
      }
    },
    { immediate: true },
  )

  return { results, searching, fromDevice, failure }
}
