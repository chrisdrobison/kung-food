import { ref, type Ref } from 'vue'
import type { CookLogEntryDetail, CookLogSummaryDetail } from '@/api'
import { toFailure } from '@/features/recipe/recipeSource'
import { loadCookLog, refreshSummary } from './cookLogSource'

interface CookLogState {
  summary: Ref<CookLogSummaryDetail | null>
  entries: Ref<CookLogEntryDetail[] | null>
  /** Why the last read of the entries failed, or null. */
  failure: Ref<string | null>
}

const shared = new Map<string, CookLogState>()

/** One recipe's cook log, shared by every control on the page so they stay in step. */
export function useCookLog(recipeId: string, seed?: CookLogSummaryDetail | null) {
  if (!shared.has(recipeId)) shared.set(recipeId, { summary: ref(seed ?? null), entries: ref(null), failure: ref(null) })
  const state = shared.get(recipeId)!
  if (seed !== undefined) state.summary.value = seed

  /** Reads the entries; those already shown stay when the read fails. */
  async function loadEntries() {
    state.failure.value = null
    try {
      state.entries.value = await loadCookLog(recipeId)
    } catch (error) {
      state.failure.value = toFailure(error).message
    }
  }

  async function refreshAfterChange() {
    try {
      state.summary.value = await refreshSummary(recipeId)
    } catch {
      // The entries below are read again; the summary catches up with the next visit.
    }
    await loadEntries()
  }

  return { summary: state.summary, entries: state.entries, failure: state.failure, loadEntries, refreshAfterChange }
}
