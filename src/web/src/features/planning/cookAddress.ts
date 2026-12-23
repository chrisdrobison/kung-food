import type { Fraction } from '@/api'
import { formatScaleText } from '@/features/cookLog/cookLog'

/** Cook mode for a planned meal: at its scale and, unless it is cooked already, naming it so the cook answers it. */
export function buildCookAddress(recipeId: string, scale: Fraction, week: string, mealId: string | null) {
  const meal = mealId ? `&week=${week}&meal=${mealId}` : ''
  return `/recipes/${recipeId}/cook?scale=${formatScaleText(scale)}${meal}`
}
