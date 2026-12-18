import type { CookLogSummaryDetail, RecipeFoodConflictDetail, RecipePhotoDetail } from '@/api'
import { type EstimatedWeight, type Quantity, type Ratio, type UnitSystem, DEFAULT_TOLERANCE, displayQuantity, ratio, renderDisplayed, scale, weightViewAmount } from '@/kitchen'

export interface Ingredient {
  id: string
  text: string
  food: string | null
  note: string | null
  quantity: Quantity | null
  /** The API's estimated weight for the stored amount; absent when it gave none. */
  weight?: EstimatedWeight
  knownFood?: { id: string; name: string; aisle: string } | null
  /** The recipe of the household this line uses. */
  subRecipe?: { id: string; title: string }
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

/** Where an imported recipe came from, or that an assistant wrote it through an access token. */
export type RecipeSource =
  | { kind: 'page'; url: string; host: string }
  | { kind: 'pasted' }
  | { kind: 'file'; fileName: string }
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
  amount?: Ratio
  /** The high end of a range such as 4 to 6. */
  amountTo?: Ratio
  unit?: string
}

export interface Recipe {
  id: string
  title: string
  source: RecipeSource | null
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
  /** Whether the household has any food someone does not eat, so the page can say what its warnings cannot promise. */
  householdAvoidsFoods?: boolean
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

export const unitOptions: { label: string; value: UnitView }[] = [
  { label: 'US', value: 'us' },
  { label: 'Metric', value: 'metric' },
  { label: 'Weight', value: 'weight' },
]

/** What the weight view counts in: grams, or ounces and pounds. */
export type WeightUnit = 'g' | 'oz'

export const weightUnitOptions: { label: string; value: WeightUnit }[] = [
  { label: 'Grams', value: 'g' },
  { label: 'Ounces', value: 'oz' },
]

/** A factor kept as text: a whole number or a fraction, above zero. */
export const isScale = (value: unknown): value is string => typeof value === 'string' && /^[1-9]\d{0,29}(\/[1-9]\d{0,29})?$/.test(value)

export function parseScale(value: string) {
  const [numerator, denominator = '1'] = value.split('/')
  return ratio(BigInt(numerator!), BigInt(denominator))
}

/** The amount at this scale and units, and whether it is an estimate (its text then begins with "~"). Empty for a line with no quantity. */
export function ingredientShown(ingredient: Ingredient, factor: ReturnType<typeof parseScale>, view: UnitView, weightUnit: WeightUnit = 'g') {
  if (!ingredient.quantity) return { text: '', estimate: false }
  if (view === 'weight') {
    const { text, isEstimate } = weightViewAmount(ingredient.quantity, ingredient.weight, factor, weightUnit === 'oz' ? 'us' : 'metric', DEFAULT_TOLERANCE)
    return { text, estimate: isEstimate }
  }
  return { text: renderDisplayed(displayQuantity(scale(ingredient.quantity, factor), view, DEFAULT_TOLERANCE)), estimate: false }
}

/** The amount at this scale and units, or an empty string for a line with no quantity. */
export const ingredientAmount = (ingredient: Ingredient, factor: ReturnType<typeof parseScale>, view: UnitView, weightUnit: WeightUnit = 'g') =>
  ingredientShown(ingredient, factor, view, weightUnit).text

const unitWords = { oz: ['ounce', 'ounces'], lb: ['pound', 'pounds'] } as const

/** An estimate's text said in words: "~250 g" is "about 250 g, estimated" and "~1 lb + 2 oz" is "about 1 pound + 2 ounces, estimated". */
export const estimateWords = (text: string) =>
  `about ${text.replace(/^~/, '').replace(/(\S+) (oz|lb)(?!\w)/g, (_all, amount: string, code: 'oz' | 'lb') => `${amount} ${unitWords[code][amount === '1' ? 0 : 1]}`)}, estimated`

export const weightNote = '~ marks an estimate from USDA average weights.'

/** The food and its note, or the original text when the line has no food. */
export const ingredientLabel = (ingredient: Ingredient) =>
  ingredient.food ? (ingredient.note ? `${ingredient.food}, ${ingredient.note}` : ingredient.food) : ingredient.text
