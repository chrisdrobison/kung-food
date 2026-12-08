import type { Fraction, IngredientLineDetail, RecipeDetail } from '@/api'
import { type Quantity, exact, findUnit, range, ratio } from '@/kitchen'
import type { Ingredient, Recipe } from './recipeView'

const fraction = (value: Fraction) => ratio(BigInt(value.numerator), BigInt(value.denominator))

function quantityOf(line: IngredientLineDetail): Quantity | null {
  if (!line.quantity || !line.food) return null
  try {
    const unit = line.unit === null ? undefined : findUnit(line.unit)
    if (line.unit !== null && !unit) return null
    const lo = fraction(line.quantity)
    return line.quantityTo ? range(lo, fraction(line.quantityTo), unit) : exact(lo, unit)
  } catch {
    return null
  }
}

const ingredientOf = (line: IngredientLineDetail): Ingredient => ({
  id: line.id,
  text: line.text,
  food: line.food,
  note: line.note,
  quantity: quantityOf(line),
})

export const recipeFromApi = (detail: RecipeDetail): Recipe => ({
  id: detail.id,
  title: detail.title,
  groups: detail.ingredientGroups.map((group) => ({
    id: group.id,
    title: group.name,
    ingredients: group.lines.map(ingredientOf),
  })),
  stepGroups: detail.stepGroups.map((group) => ({ id: group.id, title: group.name, steps: group.steps })),
})
