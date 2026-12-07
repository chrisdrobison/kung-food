import { type CountNames, type Quantity, type UnitSystem, DEFAULT_TOLERANCE, displayQuantity, ratio, renderDisplayed, scale } from '@/kitchen'

export interface Ingredient {
  name: string
  quantity: Quantity
  names?: CountNames
}

export interface IngredientGroup {
  title: string
  ingredients: Ingredient[]
}

export interface Recipe {
  id: string
  title: string
  summary: string
  groups: IngredientGroup[]
  method: string[]
  notes: string[]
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

export function ingredientAmount(ingredient: Ingredient, factor: ReturnType<typeof parseScale>, view: UnitSystem) {
  return renderDisplayed(displayQuantity(scale(ingredient.quantity, factor), view, DEFAULT_TOLERANCE), ingredient.names)
}
