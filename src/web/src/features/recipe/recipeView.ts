import type { CookLogSummaryDetail, RecipePhotoDetail } from '@/api'
import { type Quantity, type Ratio, type UnitSystem, DEFAULT_TOLERANCE, displayQuantity, ratio, renderDisplayed, scale } from '@/kitchen'

export interface Ingredient {
  id: string
  text: string
  food: string | null
  note: string | null
  quantity: Quantity | null
  knownFood?: { id: string; name: string; aisle: string } | null
}

export const foodNote = (food: { name: string; aisle: string }) => `${food.name}, ${food.aisle.replace(/([a-z])([A-Z])/g, '$1 $2').replace(/ And /, ' and ').toLowerCase()}`

export interface IngredientGroup {
  id: string
  title: string | null
  ingredients: Ingredient[]
}

export interface StepLink {
  lineId: string
  start: number
  length: number
}

export interface Step {
  id: string
  text: string
  links: StepLink[]
}

export interface StepPiece {
  text: string
  /** The ingredient line this piece stands for. */
  lineId?: string
}

/** The step's text in order as plain pieces and linked pieces; a link that does not fit the text is ignored. */
export function stepPieces(step: Step): StepPiece[] {
  const pieces: StepPiece[] = []
  let at = 0
  for (const link of [...step.links].sort((a, b) => a.start - b.start)) {
    if (link.start < at || link.length < 1 || link.start + link.length > step.text.length) continue
    if (link.start > at) pieces.push({ text: step.text.slice(at, link.start) })
    pieces.push({ text: step.text.slice(link.start, link.start + link.length), lineId: link.lineId })
    at = link.start + link.length
  }
  if (at < step.text.length) pieces.push({ text: step.text.slice(at) })
  return pieces
}

export interface StepGroup {
  id: string
  title: string | null
  steps: Step[]
}

/** Where an imported recipe came from. */
export type RecipeSource = { kind: 'page'; url: string; host: string } | { kind: 'pasted' } | { kind: 'file'; fileName: string }

/** The import an imported recipe was saved from. */
export interface RecipeImport {
  importId: string
  /** True when the recipe was imported from pasted text, so there is no saved page. */
  pasted?: boolean
  /** True when the recipe was imported from an uploaded file, so there is no saved page. */
  file?: boolean
}

/** What the recipe makes. With no amount it is words only and cannot drive scaling by servings. */
export interface RecipeYield {
  amount?: Ratio
  /** The high end of a range such as 4 to 6. */
  amountTo?: Ratio
  unit?: string
}

export interface Recipe {
  id: string
  title: string
  source: RecipeSource | null
  imported: RecipeImport | null
  /** How many times the recipe was saved again after the first save. */
  edits: number
  groups: IngredientGroup[]
  stepGroups: StepGroup[]
  /** The recipe's photo as the API describes it, when it has one. */
  photo?: RecipePhotoDetail
  /** What the cook log comes to; absent for a recipe never cooked. */
  cookLog?: CookLogSummaryDetail
  yield?: RecipeYield
  prepMinutes?: number
  cookMinutes?: number
  totalMinutes?: number
  notes: string[]
  tags: string[]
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

/** A factor kept as text: a whole number or a fraction, above zero. */
export const isScale = (value: unknown): value is string => typeof value === 'string' && /^[1-9]\d{0,8}(\/[1-9]\d{0,8})?$/.test(value)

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
