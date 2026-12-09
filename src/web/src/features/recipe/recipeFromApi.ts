import type { Fraction, IngredientLineDetail, RecipeDetail, StepDetail } from '@/api'
import { type Quantity, exact, findUnit, range, ratio } from '@/kitchen'
import { hostOf, linkable } from '@/features/import/sourceFacts'
import type { Ingredient, Recipe, RecipeImport, RecipeSource, Step } from './recipeView'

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
  detail.provenance?.kind === 'Text'
    ? { kind: 'pasted' }
    : detail.provenance?.kind === 'File'
      ? { kind: 'file', fileName: detail.provenance.fileName ?? '' }
      : detail.provenance && linkable(detail.provenance.sourceUrl)
      ? { kind: 'page', url: detail.provenance.sourceUrl, host: hostOf(detail.provenance.sourceUrl) }
      : null

const importOf = (detail: RecipeDetail): RecipeImport | null =>
  detail.provenance
    ? {
        importId: detail.provenance.importId,
        ...(detail.provenance.kind === 'Text' ? { pasted: true } : {}),
        ...(detail.provenance.kind === 'File' ? { file: true } : {}),
      }
    : null

export const recipeFromApi = (detail: RecipeDetail): Recipe => ({
  id: detail.id,
  title: detail.title,
  source: sourceOf(detail),
  imported: importOf(detail),
  edits: Math.max(0, Number(detail.version) - 1),
  groups: detail.ingredientGroups.map((group) => ({
    id: group.id,
    title: group.name,
    ingredients: group.lines.map(ingredientOf),
  })),
  stepGroups: detail.stepGroups.map((group) => ({ id: group.id, title: group.name, steps: group.steps.map(stepOf) })),
  ...(detail.photo ? { photo: detail.photo } : {}),
})
