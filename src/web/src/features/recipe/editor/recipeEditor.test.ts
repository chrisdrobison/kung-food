import { describe, expect, it } from 'vitest'
import { soup } from '@/test/recipeFakes'
import { createRecipeEditor } from './recipeEditor'

function typed(text: string) {
  const editor = createRecipeEditor()
  const line = editor.draft.ingredientGroups[0]!.lines[0]!
  editor.setLineText(line, text)
  return { editor, line }
}

const first = (editor: ReturnType<typeof createRecipeEditor>) => editor.toNewRecipe().ingredientGroups![0]!.lines![0]!

describe('a new editor', () => {
  it('starts with one ingredient group, one line, one step group and one step, and is not dirty', () => {
    const editor = createRecipeEditor()
    expect(editor.draft.ingredientGroups).toHaveLength(1)
    expect(editor.draft.ingredientGroups[0]!.lines).toHaveLength(1)
    expect(editor.draft.stepGroups).toHaveLength(1)
    expect(editor.draft.stepGroups[0]!.steps).toHaveLength(1)
    expect(editor.dirty.value).toBe(false)
  })

  it('is dirty once something is typed', () => {
    const editor = createRecipeEditor()
    editor.draft.title = 'Soup'
    expect(editor.dirty.value).toBe(true)
  })
})

describe('typing a line', () => {
  it('reads quantity, unit, food and note into chips', () => {
    const { line } = typed('1 1/2 cups flour, sifted')
    expect(line.readable).toBe(true)
    expect(line.chips).toEqual({ quantity: '1 1/2', unit: 'cup', food: 'flour', note: 'sifted' })
  })

  it('keeps the exact text typed and sends exact parts', () => {
    const { editor } = typed('1 1/2 cups flour, sifted')
    expect(first(editor)).toEqual({
      text: '1 1/2 cups flour, sifted',
      quantity: { numerator: 3, denominator: 2 },
      quantityTo: null,
      unit: 'cup',
      food: 'flour',
      note: 'sifted',
    })
  })

  it('keeps 1/3 as a fraction, never a float', () => {
    const { editor, line } = typed('1/3 cup sugar')
    expect(line.chips.quantity).toBe('1/3')
    expect(first(editor).quantity).toEqual({ numerator: 1, denominator: 3 })
  })

  it('sends a range as quantity and quantityTo', () => {
    const { editor, line } = typed('1-2 tbsp oil')
    expect(line.chips.quantity).toBe('1 to 2')
    expect(first(editor)).toMatchObject({
      quantity: { numerator: 1, denominator: 1 },
      quantityTo: { numerator: 2, denominator: 1 },
      unit: 'tbsp',
      food: 'oil',
    })
  })

  it('sends a count with no unit', () => {
    const { editor } = typed('4 garlic cloves')
    expect(first(editor)).toMatchObject({ quantity: { numerator: 4, denominator: 1 }, unit: null, food: 'garlic cloves' })
  })

  it('saves a line the parser cannot read with its text and no parts', () => {
    const { editor, line } = typed('1/0 cup mystery')
    expect(line.readable).toBe(false)
    expect(first(editor)).toEqual({
      text: '1/0 cup mystery',
      quantity: null,
      quantityTo: null,
      unit: null,
      food: null,
      note: null,
    })
  })
})

describe('correcting a chip', () => {
  it('keeps the correction while the text is left alone, and still saves the original text', () => {
    const { editor, line } = typed('2 cups flour')
    editor.setChip(line, 'quantity', '2 1/2')
    editor.setChip(line, 'unit', 'g')
    editor.setChip(line, 'food', 'plain flour')
    editor.setChip(line, 'note', 'sifted')
    expect(first(editor)).toEqual({
      text: '2 cups flour',
      quantity: { numerator: 5, denominator: 2 },
      quantityTo: null,
      unit: 'g',
      food: 'plain flour',
      note: 'sifted',
    })
  })

  it('reads a corrected quantity as a range and exact', () => {
    const { editor, line } = typed('2 cups flour')
    editor.setChip(line, 'quantity', '1/3 to 2/3')
    expect(first(editor)).toMatchObject({
      quantity: { numerator: 1, denominator: 3 },
      quantityTo: { numerator: 2, denominator: 3 },
    })
  })

  it('sends no amount when the quantity chip is emptied', () => {
    const { editor, line } = typed('2 cups flour')
    editor.setChip(line, 'quantity', '')
    expect(first(editor)).toMatchObject({ quantity: null, quantityTo: null })
  })

  it('replaces the corrections and says so when the text is edited again', () => {
    const { editor, line } = typed('2 cups flour')
    editor.setChip(line, 'food', 'plain flour')
    expect(line.replaced).toBe(false)
    editor.setLineText(line, '3 cups flour')
    expect(line.chips).toEqual({ quantity: '3', unit: 'cup', food: 'flour', note: '' })
    expect(line.replaced).toBe(true)
  })

  it('does not report a replacement when nothing was corrected', () => {
    const { line, editor } = typed('2 cups flour')
    editor.setLineText(line, '3 cups flour')
    expect(line.replaced).toBe(false)
  })

  it('clears the notice when the person corrects a chip again', () => {
    const { editor, line } = typed('2 cups flour')
    editor.setChip(line, 'food', 'x')
    editor.setLineText(line, '3 cups flour')
    editor.setChip(line, 'note', 'fine')
    expect(line.replaced).toBe(false)
  })

  it('flags a quantity it cannot read and blocks saving at that field', () => {
    const { editor, line } = typed('2 cups flour')
    editor.setChip(line, 'quantity', 'lots')
    editor.draft.title = 'Bread'
    expect(editor.check()).toEqual([
      { field: 'ingredientGroups[0].lines[0].quantity', message: expect.stringContaining('amount') },
    ])
    expect(line.chips.quantity).toBe('lots')
  })
})

describe('adding and removing', () => {
  it('adds and removes lines, groups and steps', () => {
    const editor = createRecipeEditor()
    const group = editor.draft.ingredientGroups[0]!
    const added = editor.addLine(group)
    expect(group.lines).toHaveLength(2)
    editor.removeLine(group, added)
    expect(group.lines).toHaveLength(1)

    editor.addIngredientGroup()
    expect(editor.draft.ingredientGroups).toHaveLength(2)

    const steps = editor.draft.stepGroups[0]!
    const step = editor.addStep(steps)
    expect(steps.steps).toHaveLength(2)
    editor.removeStep(steps, step)
    expect(steps.steps).toHaveLength(1)
    editor.addStepGroup()
    expect(editor.draft.stepGroups).toHaveLength(2)
  })

  it('leaves out blank lines, blank steps and new empty groups when saving', () => {
    const editor = createRecipeEditor()
    editor.draft.title = 'Soup'
    editor.setLineText(editor.draft.ingredientGroups[0]!.lines[0]!, '1 cup rice')
    editor.addLine(editor.draft.ingredientGroups[0]!)
    editor.addIngredientGroup()
    editor.addStepGroup()
    editor.draft.stepGroups[0]!.steps[0]!.text = 'Boil.'
    editor.addStep(editor.draft.stepGroups[0]!)
    expect(editor.check()).toEqual([])
    const body = editor.toNewRecipe()
    expect(body.ingredientGroups).toHaveLength(1)
    expect(body.ingredientGroups![0]!.lines).toHaveLength(1)
    expect(body.stepGroups).toHaveLength(1)
    expect(body.stepGroups![0]!.steps).toEqual(['Boil.'])
  })

  it('sends a named group and a step with line breaks as typed', () => {
    const editor = createRecipeEditor()
    editor.draft.title = '  Soup '
    editor.draft.ingredientGroups[0]!.name = 'Marinade'
    editor.draft.stepGroups[0]!.steps[0]!.text = 'Mix.\nRest.'
    const body = editor.toNewRecipe()
    expect(body.title).toBe('Soup')
    expect(body.ingredientGroups![0]!.name).toBe('Marinade')
    expect(body.stepGroups![0]!.steps).toEqual(['Mix.\nRest.'])
  })
})

describe('a blank form after a check', () => {
  it('looks the same as before, apart from the error, and is not dirty', () => {
    const editor = createRecipeEditor()
    const before = JSON.stringify(editor.draft, (k, v: unknown) => (k === 'key' ? undefined : v))
    expect(editor.check()).toHaveLength(1)
    expect(JSON.stringify(editor.draft, (k, v: unknown) => (k === 'key' ? undefined : v))).toBe(before)
    expect(editor.dirty.value).toBe(false)
  })

  it('keeps one blank row at the end of every group, and never sends it', () => {
    const editor = createRecipeEditor()
    editor.draft.title = 'Soup'
    editor.setLineText(editor.draft.ingredientGroups[0]!.lines[0]!, '1 cup rice')
    editor.addLine(editor.draft.ingredientGroups[0]!)
    editor.addLine(editor.draft.ingredientGroups[0]!)
    editor.check()
    const group = editor.draft.ingredientGroups[0]!
    expect(group.lines.map((l) => l.text)).toEqual(['1 cup rice', ''])
    expect(editor.draft.stepGroups[0]!.steps).toHaveLength(1)
    expect(editor.toNewRecipe().ingredientGroups![0]!.lines).toHaveLength(1)
    expect(editor.toNewRecipe().stepGroups![0]!.steps).toEqual([])
  })

  it('does not count a trailing blank row as a change', () => {
    const editor = createRecipeEditor(soup)
    editor.addLine(editor.draft.ingredientGroups[0]!)
    editor.addStep(editor.draft.stepGroups[0]!)
    expect(editor.dirty.value).toBe(false)
  })
})

describe('checking before saving', () => {
  it('reports a missing title', () => {
    const editor = createRecipeEditor()
    expect(editor.check()).toEqual([{ field: 'title', message: expect.stringContaining('title') }])
    editor.draft.title = '   '
    expect(editor.check().map((p) => p.field)).toEqual(['title'])
  })
})

describe('editing an existing recipe', () => {
  it('loads the stored parts without reading the text again', () => {
    const editor = createRecipeEditor(soup)
    const flour = editor.draft.ingredientGroups[0]!.lines[0]!
    expect(flour.chips).toEqual({ quantity: '1/3', unit: 'cup', food: 'flour', note: 'sifted' })
    expect(editor.draft.ingredientGroups[0]!.lines[2]!.chips.quantity).toBe('1/2 to 1')
    expect(editor.dirty.value).toBe(false)
  })

  it('sends the version and the id of every group, line and step it kept', () => {
    const editor = createRecipeEditor(soup)
    editor.draft.title = 'Better lentil soup'
    const body = editor.toUpdatedRecipe()
    expect(body.version).toBe(1)
    expect(body.title).toBe('Better lentil soup')
    expect(body.ingredientGroups!.map((g) => g.id)).toEqual(['g1', 'g2'])
    expect(body.ingredientGroups![0]!.lines!.map((l) => l.id)).toEqual(['flour', 'garlic', 'chilli', 'salt', 'loose'])
    expect(body.stepGroups!.map((g) => g.id)).toEqual(['s1', 's2'])
    expect(body.stepGroups![0]!.steps!.map((s) => s.id)).toEqual(['a', 'b'])
    expect(body.ingredientGroups![0]!.lines![2]).toMatchObject({
      quantity: { numerator: 1, denominator: 2 },
      quantityTo: { numerator: 1, denominator: 1 },
      unit: 'tsp',
      food: 'chilli flakes',
    })
    expect(body.ingredientGroups![0]!.lines![4]).toMatchObject({ food: null, quantity: null, text: 'a handful of parsley, torn' })
  })

  it('sends no id for what was added', () => {
    const editor = createRecipeEditor(soup)
    const group = editor.draft.ingredientGroups[1]!
    editor.setLineText(editor.addLine(group), '1 tsp salt')
    editor.addIngredientGroup()
    editor.setLineText(editor.draft.ingredientGroups[2]!.lines[0]!, '2 eggs')
    editor.addStep(editor.draft.stepGroups[1]!).text = 'Rest.'
    const body = editor.toUpdatedRecipe()
    expect(body.ingredientGroups![1]!.lines!.map((l) => l.id)).toEqual(['oil', null])
    expect(body.ingredientGroups![2]!.id).toBeNull()
    expect(body.ingredientGroups![2]!.lines![0]!.id).toBeNull()
    expect(body.stepGroups![1]!.steps!.map((s) => s.id)).toEqual(['c', null])
  })

  it('keeps an old correction that differs from the text, and says so when the text changes', () => {
    const editor = createRecipeEditor(soup)
    const chilli = editor.draft.ingredientGroups[0]!.lines[2]!
    editor.setLineText(chilli, '1/2 to 1 tsp chilli')
    expect(chilli.chips.food).toBe('chilli')
    expect(chilli.replaced).toBe(true)
  })

  it('is clean after markSaved and reloads a newer version', () => {
    const editor = createRecipeEditor(soup)
    editor.draft.title = 'Changed'
    expect(editor.dirty.value).toBe(true)
    editor.markSaved()
    expect(editor.dirty.value).toBe(false)
    editor.draft.title = 'Changed again'
    editor.reset({ ...soup, version: 2, title: 'Theirs' })
    expect(editor.draft.title).toBe('Theirs')
    expect(editor.toUpdatedRecipe().version).toBe(2)
    expect(editor.dirty.value).toBe(false)
  })
})
