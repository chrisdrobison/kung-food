import { defineStore } from 'pinia'
import { ref, shallowRef, watch } from 'vue'
import { onHouseholdChanged } from '@/features/household/householdChange'
import { loadCookbooks, type CookbookSummary } from '@/features/cookbook/cookbookSource'
import { useSessionStore } from '@/features/session/useSessionStore'
import { toFailure, loadRecipeTags } from './recipeSource'
import { onRecipesChanged } from './recipesChange'
import type { TagCount } from './tags'

/** The household's cookbooks and tags with their counts, shared by the side bar and the recipe list. Only the newest answer is kept. */
export const useCookbooksAndTagsStore = defineStore('recipeGroups', () => {
  const session = useSessionStore()
  const cookbooks = shallowRef<CookbookSummary[]>([])
  const tags = shallowRef<TagCount[]>([])
  const cookbooksOffline = ref(false)
  const loaded = ref(false)
  let wanted = false
  let latest = 0
  let loading = false
  let stops: Array<() => void> = []

  function drop() {
    latest++
    loading = false
    cookbooks.value = []
    tags.value = []
    cookbooksOffline.value = false
    loaded.value = false
  }

  /** Reads both again. With `unlessLoading`, a read already under way is left to finish. */
  async function refresh(unlessLoading = false) {
    if (!wanted || (unlessLoading && loading)) return
    const mine = ++latest
    loading = true
    const [books, counted] = await Promise.all([
      loadCookbooks().then(
        (list) => ({ list, offline: false }),
        (error: unknown) => ({ list: [] as CookbookSummary[], offline: toFailure(error).kind === 'unreachable' }),
      ),
      loadRecipeTags(),
    ])
    if (mine !== latest) return
    cookbooks.value = books.list
    cookbooksOffline.value = books.offline
    tags.value = counted ?? []
    loaded.value = true
    loading = false
  }

  /** Starts or stops reading: on while the shell's chrome is shown to a signed-in account. */
  function setReading(on: boolean) {
    if (on === wanted) return
    wanted = on
    if (on) {
      const refreshAgain = () => void refresh()
      window.addEventListener('online', refreshAgain)
      stops = [() => window.removeEventListener('online', refreshAgain), onRecipesChanged(refreshAgain)]
      void refresh()
    } else {
      stops.forEach((stop) => stop())
      stops = []
      drop()
    }
  }

  watch(
    () => session.account?.id,
    (account) => {
      drop()
      if (account) void refresh()
    },
  )
  onHouseholdChanged(() => {
    drop()
    void refresh()
  })

  return { cookbooks, tags, cookbooksOffline, loaded, refresh, setReading }
})
