import { computed, onBeforeUnmount, onMounted, ref, shallowRef } from 'vue'
import type { RecipePhotoDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { addRecipePhoto, failureOf, refreshRecipe, removeRecipePhoto } from '../recipeSource'
import { photoFacts, photoMaxBytes, type PhotoOwner } from './recipePhoto'

export const photoPollMs = 1500

interface Deps {
  add?: (recipeId: string, file: File) => Promise<RecipePhotoDetail | null>
  remove?: (recipeId: string) => Promise<RecipePhotoDetail | null>
  read?: (recipeId: string) => Promise<RecipePhotoDetail | null>
  intervalMs?: number
}

const readPhoto = async (recipeId: string) => (await refreshRecipe(recipeId)).photo ?? null

/** A recipe's photo: shown from what the API gave, read again while it is being prepared, added, replaced and removed. */
export function useRecipePhoto(recipeId: string, initial: RecipePhotoDetail | null | undefined, deps: Deps = {}) {
  const { add = addRecipePhoto, remove = removeRecipePhoto, read = readPhoto, intervalMs = photoPollMs } = deps
  const photo = shallowRef<RecipePhotoDetail | null>(initial ?? null)
  const owner = ref<PhotoOwner | null>(null)
  const working = ref(false)
  const problem = ref<string | null>(null)
  let timer: ReturnType<typeof setTimeout> | undefined
  let alive = true
  let run = 0

  function stopPolling() {
    run++
    clearTimeout(timer)
  }

  // Reading stops when the photo settles, the page is hidden or the server cannot be reached.
  function poll() {
    stopPolling()
    if (!alive || photo.value?.state !== 'Processing' || document.hidden) return
    const mine = run
    timer = setTimeout(async () => {
      try {
        const latest = await read(recipeId)
        if (mine !== run) return
        photo.value = latest
        poll()
      } catch {
        // The next visit to the page reads it again.
      }
    }, intervalMs)
  }

  const visibility = () => poll()

  onMounted(async () => {
    try {
      owner.value = { householdId: await useHouseholdStore().resolve(), recipeId }
    } catch {
      owner.value = null
    }
    document.addEventListener('visibilitychange', visibility)
    poll()
  })

  onBeforeUnmount(() => {
    alive = false
    stopPolling()
    document.removeEventListener('visibilitychange', visibility)
  })

  async function change(work: () => Promise<RecipePhotoDetail | null>, unreachable: string) {
    stopPolling()
    working.value = true
    problem.value = null
    try {
      photo.value = await work()
      return true
    } catch (error) {
      const failure = failureOf(error)
      problem.value = failure.kind === 'unreachable' ? unreachable : failure.message
      return false
    } finally {
      working.value = false
      poll()
    }
  }

  function choose(file: File) {
    if (file.size > photoMaxBytes) {
      problem.value = 'That photo is larger than 15 MB. Choose a smaller one.'
      return Promise.resolve(false)
    }
    return change(() => add(recipeId, file), 'Adding a photo needs a connection. Try again when you are back online.')
  }

  const discard = () => change(() => remove(recipeId), 'Removing a photo needs a connection. Try again when you are back online.')

  const facts = computed(() => (photo.value ? photoFacts(owner.value, photo.value) : null))

  return { photo, owner, working, problem, facts, choose, discard }
}
