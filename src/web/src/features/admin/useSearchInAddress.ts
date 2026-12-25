import { onBeforeUnmount, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'

const searchPause = 250

/** A search box kept in the address: typing settles into it, and going back fills the box again. */
export function useSearchInAddress() {
  const route = useRoute()
  const router = useRouter()
  const readSearch = () => (typeof route.query.search === 'string' ? route.query.search.trim() : '')

  const draft = ref(typeof route.query.search === 'string' ? route.query.search : '')
  let committed = readSearch()
  let timer: ReturnType<typeof setTimeout> | undefined

  function commit() {
    clearTimeout(timer)
    const next = draft.value.trim()
    if (next === committed) return
    committed = next
    void router.push({ query: { ...route.query, search: next || undefined, page: undefined } })
  }

  function clear() {
    draft.value = ''
    commit()
  }

  watch(draft, () => {
    clearTimeout(timer)
    timer = setTimeout(commit, searchPause)
  })

  watch(
    () => route.query.search,
    () => {
      const next = readSearch()
      if (next === committed) return
      committed = next
      clearTimeout(timer)
      draft.value = next
    },
  )

  onBeforeUnmount(() => clearTimeout(timer))

  return { draft, commit, clear, readSearch }
}
