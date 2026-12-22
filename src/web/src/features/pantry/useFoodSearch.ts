import { computed, onScopeDispose, ref, shallowRef, watch, type Ref } from 'vue'
import type { FoundFoodDetail } from '@/api'
import { findFoods, getFailureMessage } from './pantrySource'

/** Searches the catalogue for the typed text, a moment after it stops changing. */
export function useFoodSearch(text: Ref<string>) {
  const found = shallowRef<FoundFoodDetail[] | null>(null)
  const searching = ref(false)
  const problem = ref<string | null>(null)
  const answeredFor = ref<string | null>(null)
  /** Whether what is held (foods or a problem) answers the text as it is now. */
  const isCurrent = computed(() => !searching.value && answeredFor.value === text.value.trim())

  let pending: AbortController | undefined
  let timer: ReturnType<typeof setTimeout> | undefined
  const waiting = new Set<(current: boolean) => void>()

  function settleWaiting(current: boolean) {
    for (const resolve of waiting) resolve(current)
    waiting.clear()
  }

  function stop() {
    clearTimeout(timer)
    pending?.abort()
  }

  function search(delay = 250) {
    stop()
    const query = text.value.trim()
    if (!query) {
      found.value = null
      problem.value = null
      answeredFor.value = null
      searching.value = false
      return
    }
    searching.value = true
    timer = setTimeout(async () => {
      pending = new AbortController()
      const mine = pending
      try {
        const answer = await findFoods(query, mine.signal)
        if (mine.signal.aborted) return
        found.value = answer
        problem.value = null
      } catch (error) {
        if (mine.signal.aborted) return
        found.value = null
        problem.value = getFailureMessage(error)
      }
      answeredFor.value = query
      searching.value = false
      settleWaiting(true)
    }, delay)
  }

  watch(
    text,
    () => {
      settleWaiting(false)
      search()
    },
    { immediate: true, flush: 'sync' },
  )

  onScopeDispose(() => {
    stop()
    settleWaiting(false)
  })

  return {
    found,
    searching,
    problem,
    isCurrent,
    retry: () => search(0),
    /** Resolves true once the results answer the current text, false if the text changes first. */
    waitForCurrent: () => (isCurrent.value ? Promise.resolve(true) : new Promise<boolean>((resolve) => waiting.add(resolve))),
  }
}
