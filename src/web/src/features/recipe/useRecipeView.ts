import { ref, watch } from 'vue'
import { type UnitView, type WeightUnit, amountViews, isScale } from './recipeView'

const keyFor = (recipeId: string) => `kf-recipe-view:${recipeId}`
const LAST_UNITS_KEY = 'kf-recipe-units'

function read(key: string): Record<string, unknown> {
  try {
    return (JSON.parse(localStorage.getItem(key) ?? '{}') ?? {}) as Record<string, unknown>
  } catch {
    // Unreadable or unavailable storage means the defaults.
    return {}
  }
}

function keep(key: string, value: unknown) {
  try {
    localStorage.setItem(key, JSON.stringify(value))
  } catch {
    // The choice then lasts only until the page closes.
  }
}

const unitsIn = (stored: Record<string, unknown>) => amountViews.find((view) => view.units === stored.units)?.units
const weightUnitIn = (stored: Record<string, unknown>) => amountViews.find((view) => view.weightUnit && view.weightUnit === stored.weightUnit)?.weightUnit

/** The units last chosen for any recipe on this device, which a recipe not opened before starts in. */
export function lastUnits(): { units: UnitView; weightUnit: WeightUnit } {
  const stored = read(LAST_UNITS_KEY)
  return { units: unitsIn(stored) ?? 'us', weightUnit: weightUnitIn(stored) ?? 'g' }
}

/** The scale (any factor above zero, as text) and units chosen for one recipe, and grams or ounces for its weight view, kept on this device. */
export function useRecipeView(recipeId: string) {
  const stored = read(keyFor(recipeId))
  const start = 'units' in stored ? { units: unitsIn(stored) ?? 'us', weightUnit: weightUnitIn(stored) ?? 'g' } : lastUnits()
  const scale = ref(isScale(stored.scale) ? stored.scale : '1')
  const units = ref<UnitView>(start.units)
  const weightUnit = ref<WeightUnit>(start.weightUnit)

  watch([scale, units, weightUnit], () => keep(keyFor(recipeId), { scale: scale.value, units: units.value, weightUnit: weightUnit.value }))
  watch([units, weightUnit], () => keep(LAST_UNITS_KEY, { units: units.value, weightUnit: weightUnit.value }))

  return { scale, units, weightUnit }
}
