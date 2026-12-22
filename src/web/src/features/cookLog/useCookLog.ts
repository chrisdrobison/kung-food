import { ref, type Ref } from 'vue'
import type { CookLogEntryDetail, CookLogSummaryDetail } from '@/api'
import { loadCookLog, refreshSummary } from './cookLogSource'

interface CookLogState {
  summary: Ref<CookLogSummaryDetail | null>
  entries: Ref<CookLogEntryDetail[] | null>
}

const shared = new Map<string, CookLogState>()

/** One recipe's cook log, shared by every control on the page so they stay in step. */
export function useCookLog(recipeId: string, seed?: CookLogSummaryDetail | null) {
  if (!shared.has(recipeId)) shared.set(recipeId, { summary: ref(seed ?? null), entries: ref(null) })
  const state = shared.get(recipeId)!
  if (seed !== undefined) state.summary.value = seed

  async function loadEntries() {
    try {
      state.entries.value = await loadCookLog(recipeId)
    } catch {
      // Entries already shown stay; offline there are none to show.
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

  return { summary: state.summary, entries: state.entries, loadEntries, refreshAfterChange }
}
