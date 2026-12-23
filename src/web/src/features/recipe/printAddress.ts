import type { UnitView, WeightUnit } from './recipeModel'

const pickPrintUnits = (units: UnitView, weightUnit: WeightUnit) => (units === 'weight' ? (weightUnit === 'oz' ? 'Ounces' : 'Grams') : units === 'metric' ? 'Metric' : 'Us')

/** The address of the recipe's print page at the scale and units shown. */
export const buildRecipePrintAddress = (householdId: string, recipeId: string, scale: string, units: UnitView, weightUnit: WeightUnit) =>
  `/api/households/${householdId}/recipes/${recipeId}/print?scale=${encodeURIComponent(scale)}&units=${pickPrintUnits(units, weightUnit)}`
