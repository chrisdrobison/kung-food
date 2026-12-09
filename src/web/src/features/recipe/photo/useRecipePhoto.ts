import { computed, onBeforeUnmount, onMounted, ref, shallowRef } from 'vue'
import type { RecipePhotoDetail } from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { refreshRecipe } from '../recipeSource'
import { photoFacts, type PhotoOwner } from './recipePhoto'

export const photoPollMs = 1500

interface Deps {
  read?: (recipeId: string) => Promise<RecipePhotoDetail | null>
  intervalMs?: number
}

const readPhoto = async (recipeId: string) => (await refreshRecipe(recipeId)).photo ?? null

/** A recipe's photo: shown from what the API gave and read again while it is being prepared. */
export function useRecipePhoto(recipeId: string, initial: RecipePhotoDetail | null | undefined, deps: Deps = {}) {
  const { read = readPhoto, intervalMs = photoPollMs } = deps
  const photo = shallowRef<RecipePhotoDetail | null>(initial ?? null)
  const owner = ref<PhotoOwner | null>(null)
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

  const facts = computed(() => (photo.value ? photoFacts(owner.value, photo.value) : null))

  return { photo, owner, facts }
}
