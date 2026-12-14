import { ref, watch } from 'vue'
import { type UnitView, type WeightUnit, isScale, unitOptions, weightUnitOptions } from './recipeView'

const keyFor = (recipeId: string) => `kf-recipe-view:${recipeId}`

function restore(recipeId: string) {
  let scale = '1'
  let units: UnitView = 'us'
  let weightUnit: WeightUnit = 'g'
  try {
    const stored = JSON.parse(localStorage.getItem(keyFor(recipeId)) ?? '{}') as { scale?: string; units?: string; weightUnit?: string }
    if (isScale(stored.scale)) scale = stored.scale
    const known = unitOptions.find((o) => o.value === stored.units)
    if (known) units = known.value
    const knownWeightUnit = weightUnitOptions.find((o) => o.value === stored.weightUnit)
    if (knownWeightUnit) weightUnit = knownWeightUnit.value
  } catch {
    // Unreadable or unavailable storage means the defaults.
  }
  return { scale, units, weightUnit }
}

/** The scale (any factor above zero, as text) and units chosen for one recipe, and grams or ounces for its weight view, kept on this device. */
export function useRecipeView(recipeId: string) {
  const start = restore(recipeId)
  const scale = ref(start.scale)
  const units = ref<UnitView>(start.units)
  const weightUnit = ref<WeightUnit>(start.weightUnit)

  watch([scale, units, weightUnit], () => {
    try {
      localStorage.setItem(keyFor(recipeId), JSON.stringify({ scale: scale.value, units: units.value, weightUnit: weightUnit.value }))
    } catch {
      // The choice then lasts only until the page closes.
    }
  })

  return { scale, units, weightUnit }
}
