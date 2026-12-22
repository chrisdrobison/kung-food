import type { NutritionDetail } from '@/api'

const labels: Record<string, { name: string; unit: string; indent: boolean }> = {
  calories: { name: 'Calories', unit: '', indent: false },
  fat: { name: 'Fat', unit: ' g', indent: false },
  saturatedFat: { name: 'Saturated fat', unit: ' g', indent: true },
  carbohydrate: { name: 'Carbohydrate', unit: ' g', indent: false },
  fiber: { name: 'Fiber', unit: ' g', indent: true },
  sugars: { name: 'Sugars', unit: ' g', indent: true },
  protein: { name: 'Protein', unit: ' g', indent: false },
  sodium: { name: 'Sodium', unit: ' mg', indent: false },
}

export interface NutrientRow {
  key: string
  name: string
  indent: boolean
  /** What is shown: "240", "12 g", "≥ 2 g". */
  text: string
  /** What a screen reader says in place of the ≥ sign; null when the value is whole. */
  words: string | null
  partial: boolean
}

export const buildNutrientRows = (nutrition: NutritionDetail): NutrientRow[] =>
  nutrition.nutrients.flatMap((nutrient) => {
    const label = labels[nutrient.key]
    if (!label) return []
    const amount = `${nutrient.shown}${label.unit}`
    return [
      {
        key: nutrient.key,
        name: label.name,
        indent: label.indent,
        text: nutrient.partial ? `≥ ${amount}` : amount,
        words: nutrient.partial ? `at least ${amount}` : null,
        partial: nutrient.partial,
      },
    ]
  })

export const formatNutritionBasis = (nutrition: NutritionDetail): string => {
  const lines = Number(nutrition.lines)
  return `${nutrition.basis === 'serving' ? 'Per serving' : 'Whole recipe'}, from ${Number(nutrition.counted)} of ${lines} ${lines === 1 ? 'ingredient' : 'ingredients'}.`
}
