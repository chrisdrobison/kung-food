import { computed, onBeforeUnmount, ref, shallowRef } from 'vue'
import { photoMaxBytes } from './recipePhoto'

/** A photo change the editor holds until Save: a chosen file with a local preview, or a removal. */
export function useHeldPhoto() {
  const file = shallowRef<File | null>(null)
  const previewUrl = ref<string | null>(null)
  const removal = ref(false)
  const problem = ref<string | null>(null)
  const pending = computed(() => file.value !== null || removal.value)

  function release() {
    if (previewUrl.value) URL.revokeObjectURL(previewUrl.value)
    previewUrl.value = null
  }

  function choose(chosen: File) {
    problem.value = null
    if (chosen.size > photoMaxBytes) {
      problem.value = 'That photo is larger than 15 MB. Choose a smaller one.'
      return false
    }
    release()
    file.value = chosen
    previewUrl.value = URL.createObjectURL(chosen)
    removal.value = false
    return true
  }

  function discard() {
    release()
    file.value = null
    problem.value = null
  }

  function markRemoval() {
    problem.value = null
    removal.value = true
  }

  function keep() {
    removal.value = false
  }

  function clear() {
    discard()
    removal.value = false
  }

  onBeforeUnmount(release)

  return { file, previewUrl, removal, problem, pending, choose, discard, markRemoval, keep, clear }
}

export type HeldPhoto = ReturnType<typeof useHeldPhoto>
