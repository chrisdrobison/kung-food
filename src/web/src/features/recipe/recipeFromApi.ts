import type { Fraction, IngredientLineDetail, IngredientWeightDetail, RecipeDetail, StepDetail, YieldDetail } from '@/api'
import { type Quantity, type ScaleMode, exact, findUnit, range, ratio } from '@/kitchen'
import { hostOf, linkable } from '@/features/import/sourceFacts'
import type { Ingredient, IngredientWeight, Recipe, RecipeImport, RecipeSource, RecipeYield, Step } from './recipeView'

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

// A recipe cached before weights existed has no weight member.
// A copy kept before household weights has no source or basis member, and its weight is USDA's.
function weightOf(line: IngredientLineDetail): IngredientWeight | undefined {
  if (!line.weight) return undefined
  try {
    const basis = line.weight.basis as IngredientWeightDetail['basis'] | undefined
    return {
      grams: fraction(line.weight.grams),
      ...(line.weight.gramsTo ? { gramsTo: fraction(line.weight.gramsTo) } : {}),
      source: line.weight.source === 'household' ? 'household' : 'usda',
      ...(basis ? { basis: { measure: basis.measure, preparation: basis.preparation ?? null, grams: fraction(basis.grams) } } : {}),
    }
  } catch {
    return undefined
  }
}

// A recipe cached before scale modes existed has no scaleMode member.
const scaleModeOf = (mode: string | undefined): ScaleMode => (mode === 'discrete' || mode === 'sublinear' || mode === 'fixed' || mode === 'toTaste' ? mode : 'linear')

const ingredientOf = (line: IngredientLineDetail): Ingredient => {
  const quantity = quantityOf(line)
  const weight = quantity ? weightOf(line) : undefined
  return {
    id: line.id,
    text: line.text,
    food: line.food,
    note: line.note,
    quantity,
    ...(weight ? { weight } : {}),
    knownFood: line.knownFood ? { id: line.knownFood.id, name: line.knownFood.name, aisle: line.knownFood.aisle, scaleMode: scaleModeOf(line.knownFood.scaleMode) } : null,
    ...(line.subRecipe ? { subRecipe: { id: line.subRecipe.id, title: line.subRecipe.title, ...(line.subRecipe.scale ? { scale: fraction(line.subRecipe.scale) } : {}) } } : {}),
  }
}

// A recipe cached before links existed has steps with no links member.
const stepOf = (step: StepDetail): Step => ({
  id: step.id,
  text: step.text,
  links: ((step.links as StepDetail['links'] | undefined) ?? []).map((link) => ({
    lineId: link.lineId,
    start: Number(link.start),
    length: Number(link.length),
  })),
})

// A recipe cached before provenance existed has no provenance member.
const sourceOf = (detail: RecipeDetail): RecipeSource | null =>
  detail.provenance?.kind === 'Assistant'
    ? {
        kind: 'assistant',
        tokenName: detail.provenance.assistantTokenName ?? '',
        ...(linkable(detail.provenance.sourceUrl) ? { link: { url: detail.provenance.sourceUrl, host: hostOf(detail.provenance.sourceUrl) } } : {}),
      }
    : detail.provenance?.kind === 'Text'
    ? { kind: 'pasted' }
    : detail.provenance?.kind === 'File'
      ? { kind: 'file', fileName: detail.provenance.fileName ?? '', ...(detail.provenance.driveFileId ? { driveFileId: detail.provenance.driveFileId } : {}) }
      : detail.provenance && linkable(detail.provenance.sourceUrl)
      ? { kind: 'page', url: detail.provenance.sourceUrl, host: hostOf(detail.provenance.sourceUrl) }
      : null

const importOf = (detail: RecipeDetail): RecipeImport | null =>
  detail.provenance?.importId
    ? {
        importId: detail.provenance.importId,
        ...(detail.provenance.kind === 'Text' ? { pasted: true } : {}),
        ...(detail.provenance.kind === 'File' ? { file: true } : {}),
      }
    : null

const yieldOf = (detail: YieldDetail | null | undefined): RecipeYield | undefined => {
  if (!detail) return undefined
  try {
    const amount = detail.amount ? fraction(detail.amount) : undefined
    return {
      ...(amount ? { amount } : {}),
      ...(amount && detail.amountTo ? { amountTo: fraction(detail.amountTo) } : {}),
      ...(detail.unit ? { unit: detail.unit } : {}),
    }
  } catch {
    return detail.unit ? { unit: detail.unit } : undefined
  }
}

const minutesOf = (value: number | string | null | undefined) => (value === null || value === undefined ? undefined : Number(value))

// A recipe cached before yield, times and notes existed has none of those members.
const optionalFacts = (detail: RecipeDetail) => {
  const recipeYield = yieldOf(detail.yield)
  return {
    ...(recipeYield ? { yield: recipeYield } : {}),
    ...(minutesOf(detail.prepMinutes) !== undefined ? { prepMinutes: minutesOf(detail.prepMinutes) } : {}),
    ...(minutesOf(detail.cookMinutes) !== undefined ? { cookMinutes: minutesOf(detail.cookMinutes) } : {}),
    ...(minutesOf(detail.totalMinutes) !== undefined ? { totalMinutes: minutesOf(detail.totalMinutes) } : {}),
  }
}

export const recipeFromApi = (detail: RecipeDetail): Recipe => ({
  id: detail.id,
  title: detail.title,
  source: sourceOf(detail),
  ...(detail.copiedFrom
    ? { copiedFrom: { householdName: detail.copiedFrom.householdName, cookbookId: detail.copiedFrom.cookbookId, recipeId: detail.copiedFrom.recipeId } }
    : {}),
  imported: importOf(detail),
  edits: Math.max(0, Number(detail.version) - 1),
  groups: detail.ingredientGroups.map((group) => ({
    id: group.id,
    title: group.name,
    ingredients: group.lines.map(ingredientOf),
  })),
  stepGroups: detail.stepGroups.map((group) => ({ id: group.id, title: group.name, steps: group.steps.map(stepOf) })),
  ...(detail.photo ? { photo: detail.photo } : {}),
  ...(detail.cookLog ? { cookLog: detail.cookLog } : {}),
  ...(detail.foodConflicts ? { foodConflicts: detail.foodConflicts } : {}),
  ...(detail.nutrition ? { nutrition: detail.nutrition } : {}),
  ...optionalFacts(detail),
  notes: detail.notes ?? [],
  tags: detail.tags ?? [],
})
