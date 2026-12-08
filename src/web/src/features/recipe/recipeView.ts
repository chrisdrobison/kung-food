import { type Quantity, type UnitSystem, DEFAULT_TOLERANCE, displayQuantity, ratio, renderDisplayed, scale } from '@/kitchen'

export interface Ingredient {
  id: string
  text: string
  food: string | null
  note: string | null
  quantity: Quantity | null
}

export interface IngredientGroup {
  id: string
  title: string | null
  ingredients: Ingredient[]
}

export interface Step {
  id: string
  text: string
}

export interface StepGroup {
  id: string
  title: string | null
  steps: Step[]
}

export interface Recipe {
  id: string
  title: string
  groups: IngredientGroup[]
  stepGroups: StepGroup[]
}

export const scaleOptions = [
  { label: '½×', value: '1/2' },
  { label: '1×', value: '1' },
  { label: '2×', value: '2' },
  { label: '3×', value: '3' },
]

export const unitOptions: { label: string; value: UnitSystem }[] = [
  { label: 'US', value: 'us' },
  { label: 'Metric', value: 'metric' },
]

export function parseScale(value: string) {
  const [numerator, denominator = '1'] = value.split('/')
  return ratio(BigInt(numerator!), BigInt(denominator))
}

/** The amount at this scale and units, or an empty string for a line with no quantity. */
export function ingredientAmount(ingredient: Ingredient, factor: ReturnType<typeof parseScale>, view: UnitSystem) {
  if (!ingredient.quantity) return ''
  return renderDisplayed(displayQuantity(scale(ingredient.quantity, factor), view, DEFAULT_TOLERANCE))
}

/** The food and its note, or the original text when the line has no food. */
export const ingredientLabel = (ingredient: Ingredient) =>
  ingredient.food ? (ingredient.note ? `${ingredient.food}, ${ingredient.note}` : ingredient.food) : ingredient.text
