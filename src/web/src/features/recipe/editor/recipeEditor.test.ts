import { describe, expect, it } from 'vitest'
import { doughId, pizzaWithDough, soup } from '@/test/recipeFakes'
import { createRecipeEditor } from './recipeEditor'

function typeIntoEditor(text: string) {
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
    const { line } = typeIntoEditor('1 1/2 cups flour, sifted')
    expect(line.readable).toBe(true)
    expect(line.chips).toEqual({ quantity: '1 1/2', unit: 'cup', food: 'flour', note: 'sifted' })
  })

  it('keeps the exact text typed and sends exact parts', () => {
    const { editor } = typeIntoEditor('1 1/2 cups flour, sifted')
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
    const { editor, line } = typeIntoEditor('1/3 cup sugar')
    expect(line.chips.quantity).toBe('1/3')
    expect(first(editor).quantity).toEqual({ numerator: 1, denominator: 3 })
  })

  it('sends a range as quantity and quantityTo', () => {
    const { editor, line } = typeIntoEditor('1-2 tbsp oil')
    expect(line.chips.quantity).toBe('1 to 2')
    expect(first(editor)).toMatchObject({
      quantity: { numerator: 1, denominator: 1 },
      quantityTo: { numerator: 2, denominator: 1 },
      unit: 'tbsp',
      food: 'oil',
    })
  })

  it('sends a count with no unit', () => {
    const { editor } = typeIntoEditor('4 garlic cloves')
    expect(first(editor)).toMatchObject({ quantity: { numerator: 4, denominator: 1 }, unit: null, food: 'garlic cloves' })
  })

  it('saves a line the parser cannot read with its text and no parts', () => {
    const { editor, line } = typeIntoEditor('1/0 cup mystery')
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
    const { editor, line } = typeIntoEditor('2 cups flour')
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
    const { editor, line } = typeIntoEditor('2 cups flour')
    editor.setChip(line, 'quantity', '1/3 to 2/3')
    expect(first(editor)).toMatchObject({
      quantity: { numerator: 1, denominator: 3 },
      quantityTo: { numerator: 2, denominator: 3 },
    })
  })

  it('sends no amount when the quantity chip is emptied', () => {
    const { editor, line } = typeIntoEditor('2 cups flour')
    editor.setChip(line, 'quantity', '')
    expect(first(editor)).toMatchObject({ quantity: null, quantityTo: null })
  })

  it('replaces the corrections and says so when the text is edited again', () => {
    const { editor, line } = typeIntoEditor('2 cups flour')
    editor.setChip(line, 'food', 'plain flour')
    expect(line.replaced).toBe(false)
    editor.setLineText(line, '3 cups flour')
    expect(line.chips).toEqual({ quantity: '3', unit: 'cup', food: 'flour', note: '' })
    expect(line.replaced).toBe(true)
  })

  it('does not report a replacement when nothing was corrected', () => {
    const { line, editor } = typeIntoEditor('2 cups flour')
    editor.setLineText(line, '3 cups flour')
    expect(line.replaced).toBe(false)
  })

  it('clears the notice when the person corrects a chip again', () => {
    const { editor, line } = typeIntoEditor('2 cups flour')
    editor.setChip(line, 'food', 'x')
    editor.setLineText(line, '3 cups flour')
    editor.setChip(line, 'note', 'fine')
    expect(line.replaced).toBe(false)
  })

  it('flags a quantity it cannot read and blocks saving at that field', () => {
    const { editor, line } = typeIntoEditor('2 cups flour')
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
    expect(body.stepGroups![0]!.steps).toEqual([{ text: 'Boil.', links: [] }])
  })

  it('sends a named group and a step with line breaks as typed', () => {
    const editor = createRecipeEditor()
    editor.draft.title = '  Soup '
    editor.draft.ingredientGroups[0]!.name = 'Marinade'
    editor.draft.stepGroups[0]!.steps[0]!.text = 'Mix.\nRest.'
    const body = editor.toNewRecipe()
    expect(body.title).toBe('Soup')
    expect(body.ingredientGroups![0]!.name).toBe('Marinade')
    expect(body.stepGroups![0]!.steps).toEqual([{ text: 'Mix.\nRest.', links: [] }])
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

const textsOf = (group: { lines: { text: string }[] }) => group.lines.map((l) => l.text)
const idsOf = (group: { lines: { id?: string }[] }) => group.lines.map((l) => l.id)
const stepIdsOf = (group: { steps: { id?: string }[] }) => group.steps.map((s) => s.id)

describe('moving an ingredient line', () => {
  it('moves it within its group and reports where it landed', () => {
    const editor = createRecipeEditor(soup)
    const g1 = editor.draft.ingredientGroups[0]!
    const placed = editor.moveLine(g1.lines[0]!, g1, 2)
    expect(idsOf(g1)).toEqual(['garlic', 'chilli', 'flour', 'salt', 'loose'])
    expect(placed).toEqual({ group: g1, index: 2, count: 5 })
  })

  it('moves it into another group at the given place', () => {
    const editor = createRecipeEditor(soup)
    const [g1, g2] = editor.draft.ingredientGroups
    const placed = editor.moveLine(g1!.lines[1]!, g2!, 0)
    expect(idsOf(g1!)).toEqual(['flour', 'chilli', 'salt', 'loose'])
    expect(idsOf(g2!)).toEqual(['garlic', 'oil'])
    expect(placed).toEqual({ group: g2, index: 0, count: 2 })
  })

  it('sends the same ids and original text in the new place', () => {
    const editor = createRecipeEditor(soup)
    const [g1, g2] = editor.draft.ingredientGroups
    editor.moveLine(g1!.lines[0]!, g2!, 1)
    const body = editor.toUpdatedRecipe()
    expect(body.ingredientGroups!.map((g) => g.lines!.map((l) => l.id))).toEqual([
      ['garlic', 'chilli', 'salt', 'loose'],
      ['oil', 'flour'],
    ])
    expect(body.ingredientGroups![1]!.lines![1]).toMatchObject({ text: '1/3 cup flour', food: 'flour', note: 'sifted' })
    expect(editor.dirty.value).toBe(true)
  })

  it('is no change when it is dropped where it already is', () => {
    const editor = createRecipeEditor(soup)
    const g1 = editor.draft.ingredientGroups[0]!
    editor.moveLine(g1.lines[1]!, g1, 1)
    expect(idsOf(g1)).toEqual(['flour', 'garlic', 'chilli', 'salt', 'loose'])
    expect(editor.dirty.value).toBe(false)
  })

  it('keeps the trailing blank row last, and never moves it', () => {
    const editor = createRecipeEditor(soup)
    const [g1, g2] = editor.draft.ingredientGroups
    editor.addLine(g1!)
    editor.addLine(g2!)
    const blank = g2!.lines[1]!
    expect(editor.moveLine(blank, g1!, 0)).toBeNull()
    expect(editor.stepLine(blank, -1)).toBeNull()
    editor.moveLine(g1!.lines[0]!, g2!, 5)
    expect(textsOf(g2!)).toEqual(['1 tbsp oil', '1/3 cup flour', ''])
    editor.moveLine(g2!.lines[0]!, g1!, 99)
    expect(textsOf(g1!).at(-1)).toBe('')
    expect(textsOf(g1!).at(-2)).toBe('1 tbsp oil')
  })

  it('counts the places without the trailing blank row', () => {
    const editor = createRecipeEditor(soup)
    const [g1, g2] = editor.draft.ingredientGroups
    editor.addLine(g2!)
    expect(editor.moveLine(g1!.lines[0]!, g2!, 0)).toMatchObject({ index: 0, count: 2 })
  })

  it('ignores a line that is in no group', () => {
    const editor = createRecipeEditor(soup)
    const stray = createRecipeEditor(soup).draft.ingredientGroups[0]!.lines[0]!
    expect(editor.moveLine(stray, editor.draft.ingredientGroups[0]!, 0)).toBeNull()
  })
})

describe('stepping an ingredient line by one', () => {
  it('moves it one place up or down inside its group', () => {
    const editor = createRecipeEditor(soup)
    const g1 = editor.draft.ingredientGroups[0]!
    expect(editor.stepLine(g1.lines[1]!, 1)).toEqual({ group: g1, index: 2, count: 5 })
    expect(idsOf(g1)).toEqual(['flour', 'chilli', 'garlic', 'salt', 'loose'])
    expect(editor.stepLine(g1.lines[2]!, -1)).toEqual({ group: g1, index: 1, count: 5 })
    expect(idsOf(g1)).toEqual(['flour', 'garlic', 'chilli', 'salt', 'loose'])
  })

  it('moves the last line of a group to the start of the next group', () => {
    const editor = createRecipeEditor(soup)
    const [g1, g2] = editor.draft.ingredientGroups
    expect(editor.stepLine(g1!.lines[4]!, 1)).toEqual({ group: g2, index: 0, count: 2 })
    expect(idsOf(g2!)).toEqual(['loose', 'oil'])
  })

  it('moves the first line of a group to the end of the previous group, before its blank row', () => {
    const editor = createRecipeEditor(soup)
    const [g1, g2] = editor.draft.ingredientGroups
    editor.addLine(g1!)
    expect(editor.stepLine(g2!.lines[0]!, -1)).toEqual({ group: g1, index: 5, count: 6 })
    expect(textsOf(g1!).at(-1)).toBe('')
    expect(idsOf(g1!).at(-2)).toBe('oil')
  })

  it('goes nowhere at the very start or very end', () => {
    const editor = createRecipeEditor(soup)
    const [g1, g2] = editor.draft.ingredientGroups
    expect(editor.stepLine(g1!.lines[0]!, -1)).toBeNull()
    expect(editor.stepLine(g2!.lines[0]!, 1)).toBeNull()
    expect(editor.dirty.value).toBe(false)
  })

  it('does not step the last filled line past the blank row', () => {
    const editor = createRecipeEditor(soup)
    const g2 = editor.draft.ingredientGroups[1]!
    editor.addLine(g2)
    expect(editor.stepLine(g2.lines[0]!, 1)).toBeNull()
    expect(textsOf(g2)).toEqual(['1 tbsp oil', ''])
  })
})

describe('moving an ingredient group', () => {
  it('moves the whole group with its lines, ids and name', () => {
    const editor = createRecipeEditor(soup)
    const [g1, g2] = editor.draft.ingredientGroups
    expect(editor.moveIngredientGroup(g1!, 1)).toEqual({ index: 1, count: 2 })
    expect(editor.draft.ingredientGroups).toEqual([g2, g1])
    const body = editor.toUpdatedRecipe()
    expect(body.ingredientGroups!.map((g) => g.id)).toEqual(['g2', 'g1'])
    expect(body.ingredientGroups![1]!.lines!.map((l) => l.id)).toEqual(['flour', 'garlic', 'chilli', 'salt', 'loose'])
    expect(editor.dirty.value).toBe(true)
  })

  it('steps one place and stops at the ends', () => {
    const editor = createRecipeEditor(soup)
    const [g1, g2] = editor.draft.ingredientGroups
    expect(editor.stepIngredientGroup(g1!, -1)).toBeNull()
    expect(editor.stepIngredientGroup(g1!, 1)).toEqual({ index: 1, count: 2 })
    expect(editor.stepIngredientGroup(g1!, 1)).toBeNull()
    expect(editor.stepIngredientGroup(g2!, -1)).toBeNull()
    expect(editor.draft.ingredientGroups).toEqual([g2, g1])
    expect(editor.stepIngredientGroup(g1!, -1)).toEqual({ index: 0, count: 2 })
    expect(editor.draft.ingredientGroups).toEqual([g1, g2])
  })

  it('is no change when it is dropped where it is', () => {
    const editor = createRecipeEditor(soup)
    editor.moveIngredientGroup(editor.draft.ingredientGroups[0]!, 0)
    expect(editor.dirty.value).toBe(false)
  })
})

describe('removing an ingredient group', () => {
  it('moves its lines to the end of the previous group, ahead of its blank row', () => {
    const editor = createRecipeEditor(soup)
    const [g1, g2] = editor.draft.ingredientGroups
    editor.addLine(g1!)
    editor.addLine(g2!)
    const result = editor.removeIngredientGroup(g2!)
    expect(result).toEqual({ into: g1, moved: 1 })
    expect(editor.draft.ingredientGroups).toEqual([g1])
    expect(idsOf(g1!)).toEqual(['flour', 'garlic', 'chilli', 'salt', 'loose', 'oil', undefined])
    expect(textsOf(g1!).at(-1)).toBe('')
  })

  it('moves the lines of the first group to the start of the next group, in order', () => {
    const editor = createRecipeEditor(soup)
    const [g1, g2] = editor.draft.ingredientGroups
    const result = editor.removeIngredientGroup(g1!)
    expect(result).toEqual({ into: g2, moved: 5 })
    expect(idsOf(g2!)).toEqual(['flour', 'garlic', 'chilli', 'salt', 'loose', 'oil'])
  })

  it('moves the lines of a middle group to the previous one', () => {
    const editor = createRecipeEditor(soup)
    const [g1, g2] = editor.draft.ingredientGroups
    const middle = editor.addIngredientGroup()
    editor.setLineText(middle.lines[0]!, '2 eggs')
    editor.addIngredientGroup()
    expect(editor.removeIngredientGroup(middle)?.into).toBe(g2)
    expect(editor.draft.ingredientGroups).toHaveLength(3)
    expect(editor.draft.ingredientGroups).not.toContain(middle)
    expect(textsOf(g2!)).toContain('2 eggs')
    expect(editor.draft.ingredientGroups[0]).toBe(g1)
  })

  it('keeps every moved line with its id and original text, and drops the removed group from the save', () => {
    const editor = createRecipeEditor(soup)
    editor.removeIngredientGroup(editor.draft.ingredientGroups[1]!)
    const body = editor.toUpdatedRecipe()
    expect(body.ingredientGroups!.map((g) => g.id)).toEqual(['g1'])
    expect(body.ingredientGroups![0]!.lines!.map((l) => l.id)).toEqual(['flour', 'garlic', 'chilli', 'salt', 'loose', 'oil'])
    expect(body.ingredientGroups![0]!.lines![5]).toMatchObject({ text: '1 tbsp oil', unit: 'tbsp', food: 'olive oil' })
  })

  it('discards blank rows rather than moving them', () => {
    const editor = createRecipeEditor(soup)
    const [g1, g2] = editor.draft.ingredientGroups
    editor.addLine(g2!)
    editor.removeIngredientGroup(g2!)
    expect(textsOf(g1!)).not.toContain('')
    expect(g1!.lines).toHaveLength(6)
  })

  it('removes an empty group without moving anything', () => {
    const editor = createRecipeEditor(soup)
    const g2 = editor.draft.ingredientGroups[1]!
    const empty = editor.addIngredientGroup()
    expect(editor.removeIngredientGroup(empty)).toEqual({ into: g2, moved: 0 })
    expect(editor.draft.ingredientGroups).toHaveLength(2)
  })

  it('refuses to remove the only group, so no line is lost', () => {
    const editor = createRecipeEditor()
    const only = editor.draft.ingredientGroups[0]!
    editor.setLineText(only.lines[0]!, '1 cup rice')
    expect(editor.removeIngredientGroup(only)).toBeNull()
    expect(editor.draft.ingredientGroups).toEqual([only])
    expect(textsOf(only)).toEqual(['1 cup rice'])
  })

  it('says whether a group can be removed', () => {
    const editor = createRecipeEditor()
    expect(editor.canRemoveIngredientGroup.value).toBe(false)
    editor.addIngredientGroup()
    expect(editor.canRemoveIngredientGroup.value).toBe(true)
  })
})

describe('moving a step', () => {
  it('moves within a group, between groups and one place at a time', () => {
    const editor = createRecipeEditor(soup)
    const [s1, s2] = editor.draft.stepGroups
    expect(editor.moveStep(s1!.steps[0]!, s1!, 1)).toEqual({ group: s1, index: 1, count: 2 })
    expect(stepIdsOf(s1!)).toEqual(['b', 'a'])
    expect(editor.stepStep(s1!.steps[1]!, 1)).toEqual({ group: s2, index: 0, count: 2 })
    expect(stepIdsOf(s2!)).toEqual(['a', 'c'])
    expect(editor.stepStep(s2!.steps[0]!, -1)).toEqual({ group: s1, index: 1, count: 2 })
    expect(stepIdsOf(s1!)).toEqual(['b', 'a'])
    expect(editor.stepStep(s1!.steps[0]!, -1)).toBeNull()
    expect(editor.stepStep(s2!.steps[0]!, 1)).toBeNull()
  })

  it('sends the same ids and text in the new order', () => {
    const editor = createRecipeEditor(soup)
    const [s1, s2] = editor.draft.stepGroups
    editor.moveStep(s1!.steps[1]!, s2!, 0)
    const body = editor.toUpdatedRecipe()
    expect(body.stepGroups!.map((g) => g.steps!.map((s) => [s.id, s.text]))).toEqual([
      [['a', 'Warm the oil.']],
      [
        ['b', 'Add the lentils.'],
        ['c', 'Serve hot.'],
      ],
    ])
  })

  it('keeps the trailing blank step last and unmoved', () => {
    const editor = createRecipeEditor(soup)
    const [s1, s2] = editor.draft.stepGroups
    editor.addStep(s2!)
    expect(editor.moveStep(s2!.steps[1]!, s1!, 0)).toBeNull()
    expect(editor.stepStep(s2!.steps[0]!, 1)).toBeNull()
    editor.moveStep(s1!.steps[0]!, s2!, 9)
    expect(stepIdsOf(s2!)).toEqual(['c', 'a', undefined])
  })

  it('moves a step group with its steps', () => {
    const editor = createRecipeEditor(soup)
    const [s1, s2] = editor.draft.stepGroups
    expect(editor.stepStepGroup(s1!, -1)).toBeNull()
    expect(editor.stepStepGroup(s1!, 1)).toEqual({ index: 1, count: 2 })
    expect(editor.draft.stepGroups).toEqual([s2, s1])
    expect(editor.toUpdatedRecipe().stepGroups!.map((g) => g.id)).toEqual(['s2', 's1'])
    expect(editor.moveStepGroup(s1!, 0)).toEqual({ index: 0, count: 2 })
    expect(editor.toUpdatedRecipe().stepGroups!.map((g) => g.id)).toEqual(['s1', 's2'])
  })
})

describe('removing a step group', () => {
  it('moves its steps to the previous group, or to the next when it is the first', () => {
    const editor = createRecipeEditor(soup)
    const [s1, s2] = editor.draft.stepGroups
    expect(editor.removeStepGroup(s2!)).toEqual({ into: s1, moved: 1 })
    expect(stepIdsOf(s1!)).toEqual(['a', 'b', 'c'])

    const again = createRecipeEditor(soup)
    const [first, second] = again.draft.stepGroups
    expect(again.removeStepGroup(first!)).toEqual({ into: second, moved: 2 })
    expect(stepIdsOf(second!)).toEqual(['a', 'b', 'c'])
    expect(again.toUpdatedRecipe().stepGroups!.map((g) => g.id)).toEqual(['s2'])
  })

  it('puts them ahead of the blank row, and refuses to remove the only group', () => {
    const editor = createRecipeEditor(soup)
    const [s1, s2] = editor.draft.stepGroups
    editor.addStep(s1!)
    editor.removeStepGroup(s2!)
    expect(stepIdsOf(s1!)).toEqual(['a', 'b', 'c', undefined])

    expect(editor.canRemoveStepGroup.value).toBe(false)
    expect(editor.removeStepGroup(s1!)).toBeNull()
    expect(editor.draft.stepGroups).toEqual([s1])
  })
})

describe('a line that uses a recipe', () => {
  const dough = { id: doughId, title: 'Pizza dough' }
  const sent = (editor: ReturnType<typeof createRecipeEditor>) => editor.toUpdatedRecipe().ingredientGroups![0]!.lines!
  const firstLine = (editor: ReturnType<typeof createRecipeEditor>) => editor.draft.ingredientGroups[0]!.lines[0]!

  it('is linked from what the recipe says and sends the same id back unchanged', () => {
    const editor = createRecipeEditor(pizzaWithDough)

    expect(firstLine(editor).subRecipe).toEqual(dough)
    expect(sent(editor)[0]).toMatchObject({ id: 'dough', text: '1 batch pizza dough', subRecipeId: doughId })
    expect(sent(editor)[1]).not.toHaveProperty('subRecipeId')
    expect(editor.dirty.value).toBe(false)
  })

  it('links a line, which makes the editor dirty and sends the id', () => {
    const editor = createRecipeEditor(pizzaWithDough)
    const cheese = editor.draft.ingredientGroups[0]!.lines[1]!

    editor.setLineRecipe(cheese, dough)

    expect(editor.dirty.value).toBe(true)
    expect(sent(editor)[1]).toMatchObject({ text: '200 g mozzarella', subRecipeId: doughId })
  })

  it('changes the linked recipe', () => {
    const editor = createRecipeEditor(pizzaWithDough)

    editor.setLineRecipe(firstLine(editor), { id: 'other', title: 'Flatbread' })

    expect(editor.dirty.value).toBe(true)
    expect(sent(editor)[0]).toMatchObject({ subRecipeId: 'other' })
  })

  it('removes the link and keeps the line', () => {
    const editor = createRecipeEditor(pizzaWithDough)

    editor.setLineRecipe(firstLine(editor), null)

    expect(editor.dirty.value).toBe(true)
    expect(firstLine(editor).subRecipe).toBeUndefined()
    expect(sent(editor)[0]).toMatchObject({ text: '1 batch pizza dough' })
    expect(sent(editor)[0]).not.toHaveProperty('subRecipeId')
  })

  it('keeps the link while its text is edited', () => {
    const editor = createRecipeEditor(pizzaWithDough)

    editor.setLineText(firstLine(editor), '2 batches pizza dough')

    expect(sent(editor)[0]).toMatchObject({ text: '2 batches pizza dough', subRecipeId: doughId })
  })

  it('sends the id of a new recipe\'s line when it is linked', () => {
    const { editor, line } = typeIntoEditor('1 batch pizza dough')

    editor.setLineRecipe(line, dough)

    expect(first(editor)).toMatchObject({ text: '1 batch pizza dough', subRecipeId: doughId })
  })
})
