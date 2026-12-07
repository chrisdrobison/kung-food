import { ref, watch } from 'vue'
import type { UnitSystem } from '@/kitchen'
import { scaleOptions, unitOptions } from './recipeView'

const keyFor = (recipeId: string) => `kf-recipe-view:${recipeId}`

function restore(recipeId: string) {
  let scale = '1'
  let units: UnitSystem = 'us'
  try {
    const stored = JSON.parse(localStorage.getItem(keyFor(recipeId)) ?? '{}') as { scale?: string; units?: string }
    if (scaleOptions.some((o) => o.value === stored.scale)) scale = stored.scale!
    const known = unitOptions.find((o) => o.value === stored.units)
    if (known) units = known.value
  } catch {
    // Unreadable or unavailable storage means the defaults.
  }
  return { scale, units }
}

/** The scale and units chosen for one recipe, kept on this device. */
export function useRecipeView(recipeId: string) {
  const start = restore(recipeId)
  const scale = ref(start.scale)
  const units = ref<UnitSystem>(start.units)

  watch([scale, units], () => {
    try {
      localStorage.setItem(keyFor(recipeId), JSON.stringify({ scale: scale.value, units: units.value }))
    } catch {
      // The choice then lasts only until the page closes.
    }
  })

  return { scale, units }
}
