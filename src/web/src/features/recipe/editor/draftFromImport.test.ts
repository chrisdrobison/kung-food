import { describe, expect, it } from 'vitest'
import type { ImportDraftDetail, ImportDraftLineDetail } from '@/api'
import { createRecipeEditor } from './recipeEditor'
import { aiReviewOf } from './aiReview'
import { draftFromImport } from './draftFromImport'

const importLine = (over: Partial<ImportDraftLineDetail> = {}): ImportDraftLineDetail => ({
  text: '1 1/2 cups flour, sifted',
  quantity: { numerator: 3, denominator: 2 },
  quantityTo: null,
  unit: 'cup',
  food: 'flour',
  note: 'sifted',
  unsure: false,
  suggestedByAi: false,
  doubtful: false,
  ...over,
})

const imported = (over: Partial<ImportDraftDetail> = {}): ImportDraftDetail => ({
  title: 'Buttermilk Pancakes',
  ingredientGroups: [{ name: null, lines: [importLine(), importLine({ text: '2 to 3 apples', quantity: { numerator: 2, denominator: 1 }, quantityTo: { numerator: 3, denominator: 1 }, unit: null, food: 'apples', note: null })] }],
  stepGroups: [{ name: 'Cook', steps: ['Whisk.', 'Fry.'] }],
  notes: ['Keeps two days.'],
  yield: '4 servings',
  prepTimeSeconds: 600,
  cookTimeSeconds: null,
  totalTimeSeconds: 1500,
  imageUrl: 'https://recipes.example/p.jpg',
  author: 'Jane Cook',
  sourceUrl: 'https://recipes.example/pancakes',
  method: 'JsonLd',
  completeness: { hasName: true, hasIngredients: true, hasSteps: true, hasImage: true },
  aiFilled: { title: false, ingredients: false, steps: false },
  needsAiReview: false,
  ...over,
})

describe('the editor draft read from an import draft', () => {
  it('carries the title, groups, lines and steps across in their order', () => {
    const draft = draftFromImport(imported())

    expect(draft.title).toBe('Buttermilk Pancakes')
    expect(draft.ingredientGroups).toHaveLength(1)
    expect(draft.ingredientGroups[0]!.name).toBe('')
    expect(draft.ingredientGroups[0]!.lines.map((l) => l.text)).toEqual(['1 1/2 cups flour, sifted', '2 to 3 apples'])
    expect(draft.stepGroups.map((g) => [g.name, g.steps.map((s) => s.text)])).toEqual([['Cook', ['Whisk.', 'Fry.']]])
    expect(draft.stepGroups[0]!.steps.every((s) => s.links.length === 0)).toBe(true)
  })

  it('puts quantity, unit, food and note straight into the chips, a range as its two ends', () => {
    const [flour, apples] = draftFromImport(imported()).ingredientGroups[0]!.lines

    expect(flour!.chips).toEqual({ quantity: '1 1/2', unit: 'cup', food: 'flour', note: 'sifted' })
    expect(apples!.chips).toEqual({ quantity: '2 to 3', unit: '', food: 'apples', note: '' })
    expect(flour!.readable).toBe(true)
  })

  it('keeps an exact third exact', () => {
    const line = importLine({ text: '1/3 cup oil', quantity: { numerator: 1, denominator: 3 }, food: 'oil', note: null })

    const [oil] = draftFromImport(imported({ ingredientGroups: [{ name: null, lines: [line] }] })).ingredientGroups[0]!.lines

    expect(oil!.chips.quantity).toBe('1/3')
  })

  it('keeps the page text of every line, and marks the lines the parser was unsure of', () => {
    const unsure = importLine({ text: '~~ a pinch of ??? ~~', quantity: null, unit: null, food: null, note: null, unsure: true })

    const lines = draftFromImport(imported({ ingredientGroups: [{ name: null, lines: [importLine(), unsure] }] })).ingredientGroups[0]!.lines

    expect(lines[0]!.imported).toEqual({ original: '1 1/2 cups flour, sifted', unsure: false, doubtful: false, suggestedByAi: false })
    expect(lines[1]!.imported).toEqual({ original: '~~ a pinch of ??? ~~', unsure: true, doubtful: false, suggestedByAi: false })
  })

  it('shows empty quantity, unit and food boxes on an unsure line so they can be filled', () => {
    const unsure = importLine({ text: '~~ a pinch of ??? ~~', quantity: null, unit: null, food: null, note: null, unsure: true })

    const [line] = draftFromImport(imported({ ingredientGroups: [{ name: null, lines: [unsure] }] })).ingredientGroups[0]!.lines

    expect(line!.readable).toBe(true)
    expect(line!.chips).toEqual({ quantity: '', unit: '', food: '', note: '' })
    expect(line!.corrected).toBe(true)
  })

  it('has a blank group to type into when the page gave no ingredients or steps', () => {
    const draft = draftFromImport(imported({ ingredientGroups: [], stepGroups: [], title: null }))

    expect(draft.title).toBe('')
    expect(draft.ingredientGroups).toHaveLength(1)
    expect(draft.ingredientGroups[0]!.lines.map((l) => l.text)).toEqual([''])
    expect(draft.stepGroups).toHaveLength(1)
    expect(draft.stepGroups[0]!.steps.map((s) => s.text)).toEqual([''])
  })

  it('gives every key once', () => {
    const draft = draftFromImport(imported())
    const keys = [
      ...draft.ingredientGroups.flatMap((g) => [g.key, ...g.lines.map((l) => l.key)]),
      ...draft.stepGroups.flatMap((g) => [g.key, ...g.steps.map((s) => s.key)]),
    ]

    expect(new Set(keys).size).toBe(keys.length)
  })

  it('is what the editor sends to create the recipe, with the import id and the reviewed parts', () => {
    const editor = createRecipeEditor({ importId: 'import-1', draft: draftFromImport(imported()) })
    editor.setChip(editor.draft.ingredientGroups[0]!.lines[0]!, 'quantity', '2')

    expect(editor.dirty.value).toBe(true)
    const body = editor.toNewRecipe()
    expect(body.importId).toBe('import-1')
    expect(body.ingredientGroups![0]!.lines![0]).toMatchObject({
      text: '1 1/2 cups flour, sifted',
      quantity: { numerator: 2, denominator: 1 },
      unit: 'cup',
      food: 'flour',
      note: 'sifted',
    })
    expect(body.ingredientGroups![0]!.lines![1]).toMatchObject({
      quantity: { numerator: 2, denominator: 1 },
      quantityTo: { numerator: 3, denominator: 1 },
      food: 'apples',
    })
    expect(body.stepGroups![0]!.steps![0]!.text).toBe('Whisk.')
  })

  it('starts clean, so leaving without a change asks nothing', () => {
    expect(createRecipeEditor({ importId: 'import-1', draft: draftFromImport(imported()) }).dirty.value).toBe(false)
  })

  it('sends no import id for a recipe made by hand', () => {
    expect(createRecipeEditor().toNewRecipe()).not.toHaveProperty('importId')
  })
})

describe('what a model filled in', () => {
  const marked = () => imported({ needsAiReview: true, ingredientGroups: [{ name: null, lines: [importLine(), importLine({ suggestedByAi: true })] }] })

  it('keeps the mark of each line the model read', () => {
    const lines = draftFromImport(marked()).ingredientGroups[0]!.lines

    expect(lines.map((l) => l.imported!.suggestedByAi)).toEqual([false, true])
  })

  it('sends the confirmation only when something was filled in, and as what the member ticked', () => {
    const detail = marked()
    const editor = createRecipeEditor({ importId: 'import-1', draft: draftFromImport(detail), ai: aiReviewOf(detail) })

    expect(editor.toNewRecipe().aiReviewed).toBe(false)
    editor.aiConfirmed.value = true
    expect(editor.toNewRecipe().aiReviewed).toBe(true)
    expect(createRecipeEditor({ importId: 'import-1', draft: draftFromImport(imported()) }).toNewRecipe()).not.toHaveProperty('aiReviewed')
  })

  it('does not count the confirmation as a change that would be lost on leaving', () => {
    const detail = marked()
    const editor = createRecipeEditor({ importId: 'import-1', draft: draftFromImport(detail), ai: aiReviewOf(detail) })

    editor.aiConfirmed.value = true

    expect(editor.dirty.value).toBe(false)
  })

  it('marks the lines of pasted text as pasted so the editor says "As pasted"', () => {
    const lines = draftFromImport(imported({ method: 'PastedText' }), true).ingredientGroups[0]!.lines
    const page = draftFromImport(imported()).ingredientGroups[0]!.lines

    expect(lines.every((line) => line.imported?.pasted === true)).toBe(true)
    expect(page.every((line) => line.imported?.pasted === undefined)).toBe(true)
  })

  it('marks the lines of a file as from the file so the editor says "From the file"', () => {
    const lines = draftFromImport(imported({ method: 'DocumentText' }), true, true).ingredientGroups[0]!.lines

    expect(lines.every((line) => line.imported?.file === true && line.imported?.pasted === true)).toBe(true)
    expect(draftFromImport(imported(), true).ingredientGroups[0]!.lines.every((line) => line.imported?.file === undefined)).toBe(true)
  })
})
