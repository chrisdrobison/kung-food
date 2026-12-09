import { computed, ref } from 'vue'
import { ApiProblem, type ImportDetail } from '@/api'
import { undoImportOf } from '@/features/import/importSource'
import { failureOf, forgetRecipe } from '../recipeSource'

export interface UndoTarget {
  importId: string
  recipeId: string
  /** The saves after the first that the client knows of. */
  edits: number
  /** True when the import was of pasted text: what is removed is the saved text, not a page. */
  pasted?: boolean
}

interface Deps {
  undo?: (importId: string, confirmLosingEdits: boolean) => Promise<ImportDetail>
  forget?: (recipeId: string) => Promise<void>
}

const HAS_EDITS = 'urn:kungfood:problem:import-has-edits'

const times = (count: number) => (count === 1 ? 'once' : `${count} times`)

/** Undoing the import a recipe came from: what the confirmation says, and the request that does it. */
export function useUndoImport(target: UndoTarget, { undo = undoImportOf, forget = forgetRecipe }: Deps = {}) {
  const open = ref(false)
  const working = ref(false)
  const problem = ref<string | null>(null)
  const edits = ref(target.edits)

  const edited = computed(() => edits.value > 0)
  const saved = target.pasted ? 'the pasted text' : 'the saved copy of the page'
  const warning = computed(() =>
    edited.value
      ? `This recipe was edited ${times(edits.value)} after it was imported. Undoing the import removes the recipe, those edits and ${saved}.`
      : `This removes the recipe and ${saved}.`,
  )
  const confirmLabel = computed(() =>
    edited.value ? `Remove the recipe and lose ${edits.value === 1 ? 'the edit' : `${edits.value} edits`}` : 'Undo import',
  )

  function ask() {
    edits.value = target.edits
    problem.value = null
    open.value = true
  }

  function cancel() {
    if (!working.value) open.value = false
  }

  /** True once the import is undone; false when the dialog stays open with its wording or a problem changed. */
  async function confirm() {
    working.value = true
    problem.value = null
    try {
      await undo(target.importId, edited.value)
      await forget(target.recipeId)
      open.value = false
      return true
    } catch (error) {
      if (error instanceof ApiProblem && error.type === HAS_EDITS) {
        edits.value = Math.max(error.edits ?? 1, 1)
      } else {
        const failure = failureOf(error)
        problem.value =
          failure.kind === 'unreachable'
            ? 'Undoing an import needs a connection. Try again when you are back online.'
            : failure.message
      }
      return false
    } finally {
      working.value = false
    }
  }

  return { open, working, problem, edited, edits, warning, confirmLabel, ask, cancel, confirm }
}
