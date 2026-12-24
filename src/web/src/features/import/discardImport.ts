import { computed, ref } from 'vue'
import { toFailure } from '@/features/recipe/recipeSource'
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
  const discarded = ref(false)

  const warning = computed(() => {
    const kept =
      target.kind === 'File'
        ? 'The saved copy of the file'
        : target.kind === 'Text'
          ? 'The saved text'
          : 'The saved copy of the page'
    if (target.state === 'Drafted') return `${kept} and the draft are removed for good.`
    return `${kept} is removed for good${target.state === 'NeedsChoice' ? '; recipes already chosen from it are kept' : ''}.`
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
      discarded.value = true
      open.value = false
      return true
    } catch (error) {
      const failure = toFailure(error)
      problem.value =
        failure.kind === 'unreachable'
          ? 'Discarding an import needs a connection. Try again when you are back online.'
          : failure.message
      return false
    } finally {
      working.value = false
    }
  }

  return { open, working, problem, discarded, warning, ask, cancel, confirm }
}
