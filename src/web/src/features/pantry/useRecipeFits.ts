import { onScopeDispose, ref, shallowRef, watch, type Ref } from 'vue'
import { useOnline } from '@/features/export/useOnline'
import { onHouseholdChanged } from '@/features/household/householdChange'
import { toFailure } from '@/features/recipe/recipeSource'
import type { FitFacts } from './pantryFit'
import { loadRecipeFits } from './pantrySource'

export type RecipeFitsState = 'off' | 'loading' | 'ready' | 'empty' | 'offline' | 'failed'

/**
 * What the pantry says of each recipe, read while `on` is true, once more when the connection returns, and dropped when the household
 * changes. A newer ask wins over an older answer.
 */
export function useRecipeFits(on: Ref<boolean>) {
  const online = useOnline()
  const fits = shallowRef<ReadonlyMap<string, FitFacts> | null>(null)
  const state = ref<RecipeFitsState>('off')
  const message = ref('')
  let latest = 0

  function drop() {
    latest += 1
    fits.value = null
    state.value = 'off'
    message.value = ''
  }

  async function read() {
    const mine = ++latest
    if (!online.value) {
      fits.value = null
      state.value = 'offline'
      return
    }
    state.value = 'loading'
    message.value = ''
    try {
      const answer = await loadRecipeFits()
      if (mine !== latest) return
      fits.value = answer.stocked ? new Map(answer.recipes.map((fit) => [fit.recipeId, fit])) : null
      state.value = answer.stocked ? 'ready' : 'empty'
    } catch (error) {
      if (mine !== latest) return
      fits.value = null
      const failure = toFailure(error)
      state.value = failure.kind === 'unreachable' ? 'offline' : 'failed'
      message.value = failure.message
    }
  }

  watch(on, (now) => (now ? void read() : drop()), { immediate: true })
  watch(online, (now) => {
    if (now && on.value) void read()
  })
  const stop = onHouseholdChanged(() => {
    drop()
    if (on.value) void read()
  })
  onScopeDispose(() => {
    latest += 1
    stop()
  })

  return { fits, state, message }
}
