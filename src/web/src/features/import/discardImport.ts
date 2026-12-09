import { computed, ref } from 'vue'
import { failureOf } from '@/features/recipe/recipeSource'
import { discardImportOf } from './importSource'

export interface DiscardTarget {
  importId: string
  state: string
  kind?: 'Url' | 'Text' | 'File'
}

interface Deps {
  discard?: (importId: string) => Promise<void>
}

/** Discarding an import: what the confirmation says, and the request that does it. */
export function useDiscardImport(target: DiscardTarget, { discard = discardImportOf }: Deps = {}) {
  const open = ref(false)
  const working = ref(false)
  const problem = ref<string | null>(null)

  const warning = computed(() => {
    const kept =
      target.kind === 'File'
        ? 'The saved copy of the file is removed.'
        : target.kind === 'Text'
          ? 'The saved text is removed.'
          : 'The saved copy of the page is removed.'
    const more =
      target.state === 'NeedsChoice'
        ? ' Recipes you already chose from it keep their own imports.'
        : target.state === 'Drafted'
          ? ' The draft is lost.'
          : ''
    return `${kept}${more} No recipe is saved or deleted. This cannot be undone.`
  })

  function ask() {
    problem.value = null
    open.value = true
  }

  function cancel() {
    if (!working.value) open.value = false
  }

  /** True once the import is discarded; false when the dialog stays open with the reason. */
  async function confirm() {
    working.value = true
    problem.value = null
    try {
      await discard(target.importId)
      open.value = false
      return true
    } catch (error) {
      const failure = failureOf(error)
      problem.value =
        failure.kind === 'unreachable'
          ? 'Discarding an import needs a connection. Try again when you are back online.'
          : failure.message
      return false
    } finally {
      working.value = false
    }
  }

  return { open, working, problem, warning, ask, cancel, confirm }
}
