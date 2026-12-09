import { computed, ref } from 'vue'
import { deleteRecipeOf, failureOf, forgetRecipe } from '../recipeSource'

export interface DeleteTarget {
  recipeId: string
  /** The saves after the first. */
  edits: number
  /** What the recipe's import kept, when it came from one: a page, the pasted text or a file's text. */
  kept?: 'page' | 'text' | 'file'
}

interface Deps {
  remove?: (recipeId: string) => Promise<void>
  forget?: (recipeId: string) => Promise<void>
}

const times = (count: number) => (count === 1 ? 'once' : `${count} times`)

/** Deleting a recipe: what the confirmation says, and the request that does it. */
export function useDeleteRecipe(target: DeleteTarget, { remove = deleteRecipeOf, forget = forgetRecipe }: Deps = {}) {
  const open = ref(false)
  const working = ref(false)
  const problem = ref<string | null>(null)

  const lost = computed(() => {
    if (target.kept === 'page') return 'the recipe, its history and the saved copy of the page'
    if (target.kept === 'file') return 'the recipe, its history and the text taken from the file'
    if (target.kept === 'text') return 'the recipe, its history and the pasted text'
    return 'the recipe and its history'
  })
  const warning = computed(
    () =>
      `This deletes ${lost.value}.${target.edits > 0 ? ` The recipe was edited ${times(target.edits)} after it was first saved.` : ''} This cannot be undone.`,
  )

  function ask() {
    problem.value = null
    open.value = true
  }

  function cancel() {
    if (!working.value) open.value = false
  }

  /** True once the recipe is deleted; false when the dialog stays open with the reason. */
  async function confirm() {
    working.value = true
    problem.value = null
    try {
      await remove(target.recipeId)
      await forget(target.recipeId)
      open.value = false
      return true
    } catch (error) {
      const failure = failureOf(error)
      problem.value =
        failure.kind === 'unreachable' ? 'Deleting a recipe needs a connection. Try again when you are back online.' : failure.message
      return false
    } finally {
      working.value = false
    }
  }

  return { open, working, problem, warning, ask, cancel, confirm }
}
