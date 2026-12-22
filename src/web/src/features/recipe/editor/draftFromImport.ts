import type { ImportDraftDetail, ImportDraftLineDetail } from '@/api'
import {
  createBlankIngredientGroup,
  createBlankStepGroup,
  createKey,
  createEmptyChips,
  parseChips,
  areSameChips,
  toChips,
  type IngredientGroupDraft,
  type LineDraft,
  type RecipeDraft,
  type StepGroupDraft,
} from './recipeEditor'
import { toFactsFromImport } from './recipeFacts'

function toLineDraft(line: ImportDraftLineDetail, pasted: boolean, file: boolean): LineDraft {
  const chips = line.unsure ? createEmptyChips() : toChips(line)
  const read = parseChips(line.text)
  return {
    key: createKey(),
    text: line.text,
    // An unsure line shows its empty boxes so the reviewer can fill them in.
    readable: line.unsure || line.food !== null || line.quantity !== null,
    chips,
    corrected: !read || !areSameChips(chips, read),
    replaced: false,
    imported: { original: line.text, unsure: line.unsure, doubtful: line.doubtful, suggestedByAi: line.suggestedByAi, ...(pasted ? { pasted } : {}), ...(file ? { file } : {}) },
  }
}

/**
 * The editor's draft for an import's draft: the same parts in the same order, each quantity as the exact fraction or range the
 * import holds. The yield (as code read it), times and notes come across for the member to change; the image and author do not.
 */
export function draftFromImport(draft: ImportDraftDetail, pasted = false, file = false): RecipeDraft {
  const ingredientGroups: IngredientGroupDraft[] = draft.ingredientGroups.map((group) => ({
    key: createKey(),
    name: group.name ?? '',
    lines: group.lines.map((line) => toLineDraft(line, pasted, file)),
  }))
  const stepGroups: StepGroupDraft[] = draft.stepGroups.map((group) => ({
    key: createKey(),
    name: group.name ?? '',
    steps: group.steps.map((text) => ({ key: createKey(), text, links: [] })),
  }))
  return {
    title: draft.title ?? '',
    ingredientGroups: ingredientGroups.length > 0 ? ingredientGroups : [createBlankIngredientGroup()],
    stepGroups: stepGroups.length > 0 ? stepGroups : [createBlankStepGroup()],
    ...toFactsFromImport(draft),
  }
}
