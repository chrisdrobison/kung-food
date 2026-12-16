import { onMounted, shallowRef, type Ref } from 'vue'
import type { RecipePantryFitDetail } from '@/api'
import { loadRecipeFit } from './pantrySource'

/** What the pantry says of one recipe, read once when the page opens and only when online. Null when not stocked, offline or failed. */
export function useRecipeFit(recipeId: string, blocked: Ref<boolean>) {
  const fit = shallowRef<RecipePantryFitDetail | null>(null)

  onMounted(async () => {
    if (blocked.value) return
    try {
      const read = await loadRecipeFit(recipeId)
      if (read.stocked) fit.value = read
    } catch {
      fit.value = null
    }
  })

  return fit
}
