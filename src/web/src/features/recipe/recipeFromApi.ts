import type { Fraction, IngredientLineDetail, IngredientWeightDetail, RecipeDetail, StepDetail, YieldDetail } from '@/api'
import { type Quantity, type ScaleMode, createExactQuantity, findUnit, createRangeQuantity, createRational } from '@/kitchen'
import { getHost, isLinkable } from '@/features/import/sourceFacts'
import { findIngredientMentions } from './ingredientMentions'
import type { Ingredient, IngredientWeight, Recipe, RecipeImport, RecipeProvenance, RecipeYield, Step } from './recipeModel'

const toRatio = (value: Fraction) => createRational(BigInt(value.numerator), BigInt(value.denominator))

function toQuantity(line: IngredientLineDetail): Quantity | null {
  if (!line.quantity || !line.food) return null
  try {
    const unit = line.unit === null ? undefined : findUnit(line.unit)
    if (line.unit !== null && !unit) return null
    const lo = toRatio(line.quantity)
    return line.quantityTo ? createRangeQuantity(lo, toRatio(line.quantityTo), unit) : createExactQuantity(lo, unit)
  } catch {
    return null
  }
}

/** A line's weight; older cached copies have none, or no source and basis. */
function toWeight(line: IngredientLineDetail): IngredientWeight | undefined {
  if (!line.weight) return undefined
  try {
    const basis = line.weight.basis as IngredientWeightDetail['basis'] | undefined
    return {
      grams: toRatio(line.weight.grams),
      ...(line.weight.gramsTo ? { gramsTo: toRatio(line.weight.gramsTo) } : {}),
      source: line.weight.source === 'household' ? 'household' : 'usda',
      ...(basis ? { basis: { measure: basis.measure, preparation: basis.preparation ?? null, grams: toRatio(basis.grams) } } : {}),
    }
  } catch {
    return undefined
  }
}

/** The line's scale mode, linear when absent or unknown. */
const scaleModeOf = (mode: string | undefined): ScaleMode => (mode === 'discrete' || mode === 'sublinear' || mode === 'fixed' || mode === 'toTaste' ? mode : 'linear')

const toIngredient = (line: IngredientLineDetail): Ingredient => {
  const quantity = toQuantity(line)
  const weight = quantity ? toWeight(line) : undefined
  return {
    id: line.id,
    text: line.text,
    food: line.food,
    note: line.note,
    quantity,
    ...(weight ? { weight } : {}),
    knownFood: line.knownFood ? { id: line.knownFood.id, name: line.knownFood.name, aisle: line.knownFood.aisle, scaleMode: scaleModeOf(line.knownFood.scaleMode) } : null,
    ...(line.subRecipe ? { subRecipe: { id: line.subRecipe.id, title: line.subRecipe.title, ...(line.subRecipe.scale ? { scale: toRatio(line.subRecipe.scale) } : {}) } } : {}),
  }
}

/** The API's step as the page's step; missing links read as none. */
const stepOf = (step: StepDetail): Step => ({
  id: step.id,
  text: step.text,
  links: ((step.links as StepDetail['links'] | undefined) ?? []).map((link) => ({
    lineIds: [link.lineId],
    start: Number(link.start),
    length: Number(link.length),
  })),
})

/** Where the recipe came from, or null when it records nothing. */
const toRecipeSource = (detail: RecipeDetail): RecipeProvenance | null =>
  detail.provenance?.kind === 'Assistant'
    ? {
        kind: 'assistant',
        tokenName: detail.provenance.assistantTokenName ?? '',
        ...(isLinkable(detail.provenance.sourceUrl) ? { link: { url: detail.provenance.sourceUrl, host: getHost(detail.provenance.sourceUrl) } } : {}),
      }
    : detail.provenance?.kind === 'Text'
    ? { kind: 'pasted' }
    : detail.provenance?.kind === 'File'
      ? { kind: 'file', fileName: detail.provenance.fileName ?? '', ...(detail.provenance.driveFileId ? { driveFileId: detail.provenance.driveFileId } : {}) }
      : detail.provenance && isLinkable(detail.provenance.sourceUrl)
      ? { kind: 'page', url: detail.provenance.sourceUrl, host: getHost(detail.provenance.sourceUrl) }
      : null

const toRecipeImport = (detail: RecipeDetail): RecipeImport | null =>
  detail.provenance?.importId
    ? {
        importId: detail.provenance.importId,
        ...(detail.provenance.kind === 'Text' ? { pasted: true } : {}),
        ...(detail.provenance.kind === 'File' ? { file: true } : {}),
      }
    : null

export const toRecipeYield = (detail: YieldDetail | null | undefined): RecipeYield | undefined => {
  if (!detail) return undefined
  try {
    const amount = detail.amount ? toRatio(detail.amount) : undefined
    return {
      ...(amount ? { amount } : {}),
      ...(amount && detail.amountTo ? { amountTo: toRatio(detail.amountTo) } : {}),
      ...(detail.unit ? { unit: detail.unit } : {}),
    }
  } catch {
    return detail.unit ? { unit: detail.unit } : undefined
  }
}

const toMinutes = (value: number | string | null | undefined) => (value === null || value === undefined ? undefined : Number(value))

/** The recipe's yield, times and notes, omitting those it lacks. */
const pickOptionalFacts = (detail: RecipeDetail) => {
  const recipeYield = toRecipeYield(detail.yield)
  return {
    ...(recipeYield ? { yield: recipeYield } : {}),
    ...(toMinutes(detail.prepMinutes) !== undefined ? { prepMinutes: toMinutes(detail.prepMinutes) } : {}),
    ...(toMinutes(detail.cookMinutes) !== undefined ? { cookMinutes: toMinutes(detail.cookMinutes) } : {}),
    ...(toMinutes(detail.totalMinutes) !== undefined ? { totalMinutes: toMinutes(detail.totalMinutes) } : {}),
  }
}

function toGroups(detail: RecipeDetail) {
  const groups = detail.ingredientGroups.map((group) => ({ id: group.id, title: group.name, ingredients: group.lines.map(toIngredient) }))
  const stepGroups = detail.stepGroups.map((group) => ({ id: group.id, title: group.name, steps: group.steps.map(stepOf) }))
  return { groups, stepGroups: findIngredientMentions(groups, stepGroups) }
}

export const recipeFromApi = (detail: RecipeDetail): Recipe => ({
  id: detail.id,
  title: detail.title,
  source: toRecipeSource(detail),
  ...(detail.copiedFrom
    ? { copiedFrom: { householdName: detail.copiedFrom.householdName, cookbookId: detail.copiedFrom.cookbookId, recipeId: detail.copiedFrom.recipeId } }
    : {}),
  imported: toRecipeImport(detail),
  edits: Math.max(0, Number(detail.version) - 1),
  ...toGroups(detail),
  ...(detail.photo ? { photo: detail.photo } : {}),
  ...(detail.cookLog ? { cookLog: detail.cookLog } : {}),
  ...(detail.foodConflicts ? { foodConflicts: detail.foodConflicts } : {}),
  ...(detail.nutrition ? { nutrition: detail.nutrition } : {}),
  ...pickOptionalFacts(detail),
  notes: detail.notes ?? [],
  tags: detail.tags ?? [],
})
