import { reactive, ref } from 'vue'
import type { PantryUseRowDetail, StockState } from '@/api'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import { buildStockUpdate, buildUndoStockUpdate, chooseState, doesRowDiffer, isUnreadable, startDraft, type PantryUseDraft } from './pantryUse'
import { usePantry } from './usePantry'

export type PantryUseForm = ReturnType<typeof usePantryUse>

/** What "What is left?" holds: the rows as the member has them, and how they are saved with an Undo. */
export function usePantryUse() {
  const pantry = usePantry()
  const toast = useAppToast()
  const drafts = ref<PantryUseDraft[]>([])
  const unread = ref<string[]>([])
  const working = ref(false)
  const failed = ref<string | null>(null)
  useErrorToast(failed)

  function begin(rows: PantryUseRowDetail[]) {
    drafts.value = rows.map(startDraft)
    unread.value = []
  }

  const forgetUnread = (stockId: string) => (unread.value = unread.value.filter((id) => id !== stockId))

  function choose(index: number, state: StockState) {
    drafts.value[index] = chooseState(drafts.value[index]!, state)
    forgetUnread(drafts.value[index]!.row.stockId)
  }

  /** Saves the rows that differ from the pantry. Says whether the asking is over: not while an amount cannot be read or a save failed. */
  async function finish(): Promise<boolean> {
    if (working.value) return false
    unread.value = drafts.value.filter(isUnreadable).map((draft) => draft.row.stockId)
    if (unread.value.length > 0) return false
    const changed = drafts.value.filter(doesRowDiffer)
    if (changed.length === 0) return true
    const undo = changed.map((draft) => buildUndoStockUpdate(draft.row))
    failed.value = null
    working.value = true
    const kept = await pantry.setStocks(changed.map(buildStockUpdate))
    working.value = false
    if (!kept) {
      failed.value = pantry.problem.value
      return false
    }
    toast.offerUndo('Pantry updated.', () => pantry.trySetStocks(undo))
    return true
  }

  return reactive({ drafts, unread, working, begin, choose, forgetUnread, finish })
}
