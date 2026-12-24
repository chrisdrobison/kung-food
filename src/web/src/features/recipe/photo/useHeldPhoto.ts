import { computed, onBeforeUnmount, ref, shallowRef } from 'vue'
import { photoMaxBytes } from './recipePhoto'

export interface HeldPhotoState {
  file: File | null
  removal: boolean
}

/** A photo change the editor holds until Save: a chosen file with a local preview, or a removal. `around` wraps each change a person makes. */
export function useHeldPhoto(around: (apply: () => void) => void = (apply) => apply()) {
  const file = shallowRef<File | null>(null)
  const previewUrl = ref<string | null>(null)
  const removal = ref(false)
  const problem = ref<string | null>(null)
  const pending = computed(() => file.value !== null || removal.value)

  function release() {
    if (previewUrl.value) URL.revokeObjectURL(previewUrl.value)
    previewUrl.value = null
  }

  function hold(chosen: File) {
    release()
    file.value = chosen
    previewUrl.value = URL.createObjectURL(chosen)
    removal.value = false
  }

  function choose(chosen: File) {
    problem.value = null
    if (chosen.size > photoMaxBytes) {
      problem.value = 'That photo is larger than 15 MB. Choose a smaller one.'
      return false
    }
    around(() => hold(chosen))
    return true
  }

  function drop() {
    release()
    file.value = null
    problem.value = null
  }

  const discard = () => around(drop)

  function markRemoval() {
    problem.value = null
    around(() => (removal.value = true))
  }

  const keep = () => around(() => (removal.value = false))

  function clear() {
    drop()
    removal.value = false
  }

  const capture = (): HeldPhotoState => ({ file: file.value, removal: removal.value })
  const isSame = (kept: HeldPhotoState) => kept.file === file.value && kept.removal === removal.value

  /** Puts a kept change back, with a new preview of its file. */
  function restore(kept: HeldPhotoState) {
    if (kept.file !== file.value) {
      if (kept.file) hold(kept.file)
      else drop()
    }
    removal.value = kept.removal
  }

  onBeforeUnmount(release)

  return { file, previewUrl, removal, problem, pending, choose, discard, markRemoval, keep, clear, capture, isSame, restore }
}

export type HeldPhoto = ReturnType<typeof useHeldPhoto>
