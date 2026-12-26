import type { CookLogSummaryDetail, NutritionDetail, RecipeFoodConflictDetail, RecipePhotoDetail } from '@/api'
import { type LineWeight, type Quantity, type Rational, type ScaleMode, type UnitSystem, DEFAULT_TOLERANCE, displayByScaleMode, resolveScaleMode, isNotScaled, createRational, renderDisplayed, shouldTasteAndAdjust, displayWeightView } from '@/kitchen'

/** The portion a line's weight was worked out from, for one of its measure, as the API gives it. */
export interface WeightBasis {
  measure: string
  preparation: string | null
  grams: Rational
}

/** The API's weight for the stored amount. `basis` is absent in a copy kept before the API sent it. */
export type IngredientWeight = LineWeight & { basis?: WeightBasis }

export interface Ingredient {
  id: string
  text: string
  food: string | null
  note: string | null
  quantity: Quantity | null
  /** The API's weight for the stored amount, USDA's estimate or the household's own; absent when it gave none. */
  weight?: IngredientWeight
  /** `scaleMode` is absent for a copy kept before the API sent it, and then reads as linear. */
  knownFood?: { id: string; name: string; aisle: string; scaleMode?: ScaleMode } | null
  /** The recipe of the household this line uses; `scale` is what the API gives for how much of it the line asks for. */
  subRecipe?: { id: string; title: string; scale?: Rational }
}

export const formatFoodNote = (food: { name: string; aisle: string }) => `${food.name}, ${food.aisle.replace(/([a-z])([A-Z])/g, '$1 $2').replace(/ And /, ' and ').toLowerCase()}`

export interface IngredientGroup {
  id: string
  title: string | null
  ingredients: Ingredient[]
}

export interface StepLink {
  /** One line for a link made by hand; a found one has more when lines tie. */
  lineIds: string[]
  start: number
  length: number
  /** Set for a mention the app found itself; it is not stored. */
  found?: true
}

export interface Step {
  id: string
  text: string
  links: StepLink[]
}

export interface StepPiece {
  text: string
  /** The ingredient lines this piece stands for. */
  lineIds?: string[]
}

/** The step's text in order as plain pieces and linked pieces; a link that does not fit the text is ignored. */
export function splitStepIntoPieces(step: Step): StepPiece[] {
  const pieces: StepPiece[] = []
  let at = 0
  for (const link of [...step.links].sort((a, b) => a.start - b.start)) {
    if (link.start < at || link.length < 1 || link.start + link.length > step.text.length) continue
    if (link.start > at) pieces.push({ text: step.text.slice(at, link.start) })
    pieces.push({ text: step.text.slice(link.start, link.start + link.length), lineIds: link.lineIds })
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

/** Where an imported recipe came from, or that an assistant wrote it through an access token. */
export type RecipeProvenance =
  | { kind: 'page'; url: string; host: string }
  | { kind: 'pasted' }
  | { kind: 'file'; fileName: string; driveFileId?: string }
  | { kind: 'assistant'; tokenName: string; link?: { url: string; host: string } }

/** Whose recipe this one was copied from. The shared recipe it names may no longer be there. */
export interface RecipeCopiedFrom {
  householdName: string
  cookbookId: string
  recipeId: string
}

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
  amount?: Rational
  /** The high end of a range such as 4 to 6. */
  amountTo?: Rational
  unit?: string
}

export interface Recipe {
  id: string
  title: string
  source: RecipeProvenance | null
  /** Set for a copy of another household's recipe; absent for the rest, and for a copy kept before the API sent it. */
  copiedFrom?: RecipeCopiedFrom
  imported: RecipeImport | null
  /** How many times the recipe was saved again after the first save. */
  edits: number
  groups: IngredientGroup[]
  stepGroups: StepGroup[]
  /** The recipe's photo as the API describes it, when it has one. */
  photo?: RecipePhotoDetail
  /** What the cook log comes to; absent for a recipe never cooked. */
  cookLog?: CookLogSummaryDetail
  /** Foods on the recipe's lines that an eater does not eat; absent for a copy kept before the API sent them. */
  foodConflicts?: RecipeFoodConflictDetail[]
  /** What the recipe holds per serving, as the API estimates it; absent when no line is counted, and for a copy kept before the API sent it. */
  nutrition?: NutritionDetail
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

/** What a recipe's amounts are shown in: a unit system, or grams where Kung Food can weigh the line. */
export type UnitView = UnitSystem | 'weight'

/** What the weight view counts in: grams, or ounces and pounds. */
export type WeightUnit = 'g' | 'oz'

export const amountViews: { label: string; units: UnitView; weightUnit?: WeightUnit }[] = [
  { label: 'US', units: 'us' },
  { label: 'Metric', units: 'metric' },
  { label: 'Grams', units: 'weight', weightUnit: 'g' },
  { label: 'Ounces', units: 'weight', weightUnit: 'oz' },
]

/** A factor kept as text: a whole number or a fraction, above zero. */
export const isScale = (value: unknown): value is string => typeof value === 'string' && /^[1-9]\d{0,29}(\/[1-9]\d{0,29})?$/.test(value)

export function parseScale(value: string) {
  const [numerator, denominator = '1'] = value.split('/')
  return createRational(BigInt(numerator!), BigInt(denominator))
}

/** The line's amount at this scale and units, with whether it is an estimate, weighed, to taste or not scaled. */
export function describeShownIngredient(ingredient: Ingredient, factor: ReturnType<typeof parseScale>, view: UnitView, weightUnit: WeightUnit = 'g') {
  if (!ingredient.quantity) return { text: '', estimate: false, weighed: false, tasteAdjust: false, notScaled: false }
  const mode = resolveScaleMode(ingredient.knownFood?.scaleMode ?? 'linear', ingredient.note)
  const tasteAdjust = shouldTasteAndAdjust(ingredient.quantity, factor, mode)
  const fixed = isNotScaled(ingredient.quantity, factor, mode)
  if (view === 'weight') {
    const { text, isEstimate, weighed } = displayWeightView(ingredient.quantity, ingredient.weight, factor, weightUnit === 'oz' ? 'us' : 'metric', DEFAULT_TOLERANCE, mode)
    return { text, estimate: isEstimate, weighed, tasteAdjust, notScaled: fixed }
  }
  return { text: renderDisplayed(displayByScaleMode(ingredient.quantity, factor, mode, view, DEFAULT_TOLERANCE)), estimate: false, weighed: false, tasteAdjust, notScaled: fixed }
}

/** The amount at this scale and units, or an empty string for a line with no quantity. */
export const formatIngredientAmount = (ingredient: Ingredient, factor: ReturnType<typeof parseScale>, view: UnitView, weightUnit: WeightUnit = 'g') =>
  describeShownIngredient(ingredient, factor, view, weightUnit).text

const unitWords = { oz: ['ounce', 'ounces'], lb: ['pound', 'pounds'] } as const

/** An estimate's text said in words: "~250 g" is "about 250 g, estimated" and "~1 lb + 2 oz" is "about 1 pound + 2 ounces, estimated". */
export const formatSpokenEstimate = (text: string) =>
  `about ${text.replace(/^~/, '').replace(/(\S+) (oz|lb)(?!\w)/g, (_all, amount: string, code: 'oz' | 'lb') => `${amount} ${unitWords[code][amount === '1' ? 0 : 1]}`)}, estimated`

export const weightNote = '~ means about: the weight is estimated from averages for that food.'

/** The food and its note, or the original text when the line has no food. */
export const formatIngredientLabel = (ingredient: Ingredient) =>
  ingredient.food ? (ingredient.note ? `${ingredient.food}, ${ingredient.note}` : ingredient.food) : ingredient.text
