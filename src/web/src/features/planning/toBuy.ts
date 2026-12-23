import type { Fraction, RecipeLineFitDetail, RecipePantryFitDetail } from '@/api'
import { formatScaleText } from '@/features/cookLog/cookLog'
import { formatIngredientAmount, parseScale, type Ingredient, type Recipe } from '@/features/recipe/recipeModel'
import { getLastUnits } from '@/features/recipe/useRecipeViewSettings'

export interface ToBuy {
  rows: { id: string; name: string; amount: string }[]
  /** Lines the food list does not know. */
  check: number
  have: string | null
  low: string | null
  substitutes: string[]
  everything: boolean
}

const capitaliseFirst = (text: string) => text.charAt(0).toUpperCase() + text.slice(1)
const readName = (ingredient: Ingredient) => ingredient.food ?? ingredient.text

/** What the pantry's answer says a recipe needs at a scale; null when the pantry holds nothing. */
export function describeToBuy(recipe: Recipe, fit: RecipePantryFitDetail, scale: Fraction): ToBuy | null {
  if (!fit.stocked) return null
  const ingredients = new Map(recipe.groups.flatMap((group) => group.ingredients).map((ingredient) => [ingredient.id, ingredient]))
  const lines = fit.lines.flatMap((line) => {
    const ingredient = ingredients.get(line.lineId)
    return ingredient ? [{ ...line, ingredient }] : []
  })
  const listNames = (wanted: (line: RecipeLineFitDetail) => boolean) => [...new Set(lines.filter(wanted).map((line) => readName(line.ingredient).toLowerCase()))]
  const factor = parseScale(formatScaleText(scale))
  const { units, weightUnit } = getLastUnits()
  const rows = lines
    .filter((line) => line.fit === 'ToBuy')
    .map(({ ingredient }) => ({ id: ingredient.id, name: capitaliseFirst(readName(ingredient)), amount: formatIngredientAmount(ingredient, factor, units, weightUnit) }))
  const have = listNames((line) => line.fit === 'OnHand' || line.fit === 'Staple')
  const low = listNames((line) => line.low)
  const check = lines.filter((line) => line.fit === 'Unrecognised').length
  return {
    rows,
    check,
    have: have.length > 0 ? `You have ${have.join(', ')}.` : null,
    low: low.length > 0 ? `Low: ${low.join(', ')}.` : null,
    substitutes: lines
      .filter((line) => line.fit === 'Substitute' && line.substitute)
      .map((line) => `Use ${line.substitute!.toLowerCase()} for the ${readName(line.ingredient).toLowerCase()}.`),
    everything: rows.length === 0 && check === 0,
  }
}
