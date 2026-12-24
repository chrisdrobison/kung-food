import { describe, expect, it } from 'vitest'
import { soup } from '@/test/recipeFakes'
import { createRecipeEditor, needsCheck, type RecipeEditor } from './recipeEditor'

const texts = (editor: RecipeEditor) => editor.draft.ingredientGroups.map((group) => group.lines.map((line) => line.text))
const names = (editor: RecipeEditor) => editor.draft.ingredientGroups.map((group) => group.name)
const groupAt = (editor: RecipeEditor, at: number) => editor.draft.ingredientGroups[at]!
const lineAt = (editor: RecipeEditor, group: number, at: number) => groupAt(editor, group).lines[at]!

describe('taking changes back', () => {
  it('returns a line typed back to its stored parts, with nothing to undo', () => {
    const editor = createRecipeEditor(soup)
    const flour = lineAt(editor, 0, 0)
    editor.setLineText(flour, '2 cups rye')
    editor.setLineText(flour, '1/3 cup flour')
    expect(flour.chips.note).toBe('sifted')
    expect(editor.changes.value).toBe(0)
    expect(editor.dirty.value).toBe(false)
  })

  it('counts an added line only once something is typed in it, and takes line and text back together', () => {
    const editor = createRecipeEditor(soup)
    const added = editor.addLine(groupAt(editor, 1))
    expect(editor.changes.value).toBe(0)
    editor.setLineText(added, '1 cup rice')
    expect(editor.changes.value).toBe(1)
    editor.undo()
    expect(texts(editor)[1]).toEqual(['1 tbsp oil'])
  })

  it('removes a blank line that is closed, with no change left', () => {
    const editor = createRecipeEditor(soup)
    const added = editor.addLine(groupAt(editor, 1))
    editor.discardIfBlank('line', added.key)
    expect(texts(editor)[1]).toEqual(['1 tbsp oil'])
    expect(editor.changes.value).toBe(0)
  })

  it('brings no blank line back that was open when the change was made', () => {
    const editor = createRecipeEditor(soup)
    const added = editor.addLine(groupAt(editor, 1))
    editor.addTag('Winter')
    editor.discardIfBlank('line', added.key)
    editor.undo()
    expect(texts(editor)[1]).toEqual(['1 tbsp oil'])
  })

  it('keeps the blank line that is still open', () => {
    const editor = createRecipeEditor(soup)
    const added = editor.addLine(groupAt(editor, 1))
    editor.addTag('Winter')
    editor.undo(added.key)
    expect(texts(editor)[1]).toEqual(['1 tbsp oil', ''])
  })

  it('drops a stored line that is cleared and closed, and takes that back', () => {
    const editor = createRecipeEditor(soup)
    const oil = lineAt(editor, 1, 0)
    editor.setLineText(oil, '')
    editor.discardIfBlank('line', oil.key)
    expect(texts(editor)[1]).toEqual([])
    expect(editor.changes.value).toBe(1)
    editor.undo()
    expect(texts(editor)[1]).toEqual(['1 tbsp oil'])
  })

  it('takes a move, a removal and a paste back one at a time', () => {
    const editor = createRecipeEditor(soup)
    const before = texts(editor)
    editor.stepLine(lineAt(editor, 0, 0), 1)
    editor.removeLine(groupAt(editor, 1), lineAt(editor, 1, 0))
    editor.paste(groupAt(editor, 0), lineAt(editor, 0, 0), '2 eggs\nSauce:\n1 cup cream')
    expect(editor.changes.value).toBe(3)
    editor.undo()
    editor.undo()
    editor.undo()
    expect(texts(editor)).toEqual(before)
    expect(editor.dirty.value).toBe(false)
  })

  it('records no change for a move that goes nowhere', () => {
    const editor = createRecipeEditor(soup)
    editor.stepLine(lineAt(editor, 0, 0), -1)
    expect(editor.changes.value).toBe(0)
  })

  it('forgets the changes once saved', () => {
    const editor = createRecipeEditor(soup)
    editor.set(editor.draft, 'title', 'Stew')
    editor.markSaved()
    expect(editor.changes.value).toBe(0)
    expect(editor.undo()).toBeNull()
  })
})

describe('headings', () => {
  it('splits a list at a line into a new heading, taken back with its name in one go', () => {
    const editor = createRecipeEditor(soup)
    const group = editor.splitAt('ingredient', lineAt(editor, 0, 2).key)!
    editor.set(group, 'name', 'Spices')
    expect(names(editor)).toEqual(['Soup', 'Spices', 'Finish'])
    expect(texts(editor)[1]).toEqual(['1/2 to 1 tsp chilli', 'salt to taste', 'a handful of parsley, torn'])
    editor.undo()
    expect(names(editor)).toEqual(['Soup', 'Finish'])
  })

  it('names an unnamed group instead of splitting it at its first line', () => {
    const editor = createRecipeEditor()
    const group = groupAt(editor, 0)
    expect(editor.splitAt('ingredient', group.lines[0]!.key)).toBe(group)
    expect(editor.draft.ingredientGroups).toHaveLength(1)
  })

  it('names the last group when it is unnamed and empty, else starts a new one with no line', () => {
    const editor = createRecipeEditor()
    editor.discardIfBlank('line', lineAt(editor, 0, 0).key)
    expect(editor.addHeading('ingredient')).toBe(groupAt(editor, 0))
    editor.set(groupAt(editor, 0), 'name', 'Base')
    expect(editor.addHeading('ingredient')).toBe(groupAt(editor, 1))
    expect(groupAt(editor, 1).lines).toEqual([])
  })

  it('joins the lines of a removed heading to the group above, and only clears the name of the first', () => {
    const editor = createRecipeEditor(soup)
    editor.removeIngredientGroup(groupAt(editor, 1))
    expect(texts(editor)).toEqual([expect.arrayContaining(['1 tbsp oil'])])
    editor.removeIngredientGroup(groupAt(editor, 0))
    expect(names(editor)).toEqual([''])
    expect(groupAt(editor, 0).lines).toHaveLength(6)
  })

  describe.each(['ingredient', 'step'] as const)('a new %s heading that is never named', (list) => {
    const listRows = (editor: RecipeEditor) =>
      list === 'ingredient'
        ? editor.draft.ingredientGroups.map((group) => [group.name, ...group.lines.map((line) => line.text)])
        : editor.draft.stepGroups.map((group) => [group.name, ...group.steps.map((step) => step.text)])
    const kind = `${list}-heading` as const

    function split() {
      const editor = createRecipeEditor(soup)
      const before = listRows(editor)
      const key = list === 'ingredient' ? lineAt(editor, 0, 1).key : editor.draft.stepGroups[0]!.steps[1]!.key
      const group = editor.splitAt(list, key)!
      return { editor, before, group }
    }

    it('is no change, while it is open and after', () => {
      const { editor, before, group } = split()
      editor.leave(group, 'name')
      expect(editor.changes.value).toBe(0)
      expect(editor.dirty.value).toBe(false)
      editor.discardIfBlank(kind, group.key)
      expect(listRows(editor)).toEqual(before)
      expect(editor.changes.value).toBe(0)
    })

    it('is no change when its bin takes it away', () => {
      const { editor, before, group } = split()
      if (list === 'ingredient') editor.removeIngredientGroup(group as (typeof editor.draft.ingredientGroups)[number])
      else editor.removeStepGroup(group as (typeof editor.draft.stepGroups)[number])
      expect(listRows(editor)).toEqual(before)
      expect(editor.changes.value).toBe(0)
    })

    it('is not saved, even while it is open', () => {
      const { editor, before, group } = split()
      editor.check(group.key)
      expect(listRows(editor)).toEqual(before)
    })

    it('is not brought back by undoing a change made while it was open', () => {
      const { editor, before, group } = split()
      editor.addTag('Winter')
      expect(editor.changes.value).toBe(1)
      editor.discardIfBlank(kind, group.key)
      editor.undo()
      expect(listRows(editor)).toEqual(before)
      expect(editor.changes.value).toBe(0)
    })
  })

  it('counts a heading named after its field was left as one change', () => {
    const editor = createRecipeEditor(soup)
    const group = editor.splitAt('ingredient', lineAt(editor, 0, 2).key)!
    editor.leave(group, 'name')
    editor.set(group, 'name', 'Spices')
    expect(editor.changes.value).toBe(1)
  })

  it('joins a blank heading moved to the top to the unnamed lines after it', () => {
    const editor = createRecipeEditor({ ...soup, ingredientGroups: [{ ...soup.ingredientGroups[0]!, name: null }] })
    const group = editor.splitAt('ingredient', lineAt(editor, 0, 2).key)!
    editor.stepIngredientGroup(groupAt(editor, 1), -1)
    editor.discardIfBlank('ingredient-heading', group.key)
    expect(editor.draft.ingredientGroups.map((g) => g.id)).toEqual(['g1'])
    expect(texts(editor)[0]![0]).toBe('1/2 to 1 tsp chilli')
    expect(groupAt(editor, 0).lines).toHaveLength(5)
  })

  it('leaves a group that an import gave no name where it is', () => {
    const { draft } = createRecipeEditor(soup)
    for (const group of draft.ingredientGroups) delete group.id
    draft.ingredientGroups[1]!.name = ''
    const editor = createRecipeEditor({ importId: 'i', draft })
    const group = editor.splitAt('ingredient', lineAt(editor, 1, 0).key)!
    editor.discardIfBlank('ingredient-heading', group.key)
    expect(names(editor)).toEqual(['Soup', ''])
  })

  it('keeps an import’s emptied unnamed group through Undo while a new heading is open', () => {
    const { draft } = createRecipeEditor(soup)
    for (const group of draft.ingredientGroups) delete group.id
    draft.ingredientGroups[1]!.name = ''
    const editor = createRecipeEditor({ importId: 'i', draft })
    const heading = editor.addHeading('ingredient')
    editor.stepLine(lineAt(editor, 1, 0), 1)
    editor.addTag('Winter')
    editor.undo(heading.key)
    editor.discardIfBlank('ingredient-heading', heading.key)
    expect(texts(editor)[1]).toEqual(['1 tbsp oil'])
    expect(editor.dirty.value).toBe(false)
  })

  it('keeps a blank heading that is open through Undo', () => {
    const editor = createRecipeEditor(soup)
    const heading = editor.addHeading('ingredient')
    editor.addTag('Winter')
    editor.undo(heading.key)
    expect(names(editor)).toEqual(['Soup', 'Finish', ''])
  })

  it('joins the lines of a pasted heading whose name is cleared', () => {
    const editor = createRecipeEditor(soup)
    editor.paste(groupAt(editor, 1), lineAt(editor, 1, 0), '2 eggs\nSauce:\n1 cup cream')
    const sauce = groupAt(editor, 2)
    editor.set(sauce, 'name', '')
    editor.discardIfBlank('ingredient-heading', sauce.key)
    expect(names(editor)).toEqual(['Soup', 'Finish'])
    expect(texts(editor)[1]).toContain('1 cup cream')
  })

  it('keeps the first lines of a recipe stored with none apart from a heading moved above them', () => {
    const editor = createRecipeEditor({ ...soup, ingredientGroups: [] })
    editor.setLineText(editor.addToLastGroup('ingredient') as Parameters<typeof editor.setLineText>[0], '1 cup flour')
    const sauce = editor.addHeading('ingredient')
    editor.set(sauce, 'name', 'Sauce')
    editor.setLineText(editor.addLine(groupAt(editor, 1)), '1 cup cream')
    editor.stepIngredientGroup(groupAt(editor, 1), -1)
    editor.check()
    expect(texts(editor)).toEqual([['1 cup cream'], ['1 cup flour']])
  })

  it('keeps a blank heading at the top out of a named one after it', () => {
    const editor = createRecipeEditor(soup)
    const heading = editor.splitAt('ingredient', lineAt(editor, 0, 2).key)!
    editor.stepIngredientGroup(groupAt(editor, 1), -1)
    editor.discardIfBlank('ingredient-heading', heading.key)
    expect(names(editor)).toEqual(['', 'Soup', 'Finish'])
    expect(editor.changes.value).toBe(1)
  })

  it('sends no group for a recipe stored with none when an added one is left empty', () => {
    const editor = createRecipeEditor({ ...soup, stepGroups: [] })
    const step = editor.addToLastGroup('step')
    editor.discardIfBlank('step', step.key)
    editor.check()
    expect(editor.toUpdatedRecipe().stepGroups).toEqual([])
  })
})

describe('a line to check', () => {
  const importLine = () => {
    const editor = createRecipeEditor(soup)
    const line = lineAt(editor, 0, 0)
    line.imported = { original: '⅓ c flour (or so)', unsure: false, doubtful: true, suggestedByAi: false }
    return { editor, line }
  }

  it('is one the reader doubted, until it is looked at', () => {
    const { editor, line } = importLine()
    expect(needsCheck(line)).toBe(true)
    editor.markChecked(line)
    expect(needsCheck(line)).toBe(false)
    editor.undo()
    expect(needsCheck(lineAt(editor, 0, 0))).toBe(true)
  })

  it.each([
    ['text', (editor: RecipeEditor, line: Parameters<typeof needsCheck>[0]) => editor.setLineText(line, '1/2 cup flour')],
    ['a part', (editor: RecipeEditor, line: Parameters<typeof needsCheck>[0]) => editor.setChip(line, 'note', 'fine')],
  ])('is checked off by changing its %s', (_what, change) => {
    const { editor, line } = importLine()
    change(editor, line)
    expect(needsCheck(line)).toBe(false)
  })
})

describe('adding an ingredient to a step', () => {
  it('links the food where the step says it, or writes it in brackets', () => {
    const editor = createRecipeEditor(soup)
    const step = editor.addStep(editor.draft.stepGroups[0]!)
    editor.setStepText(step, 'Add the flour.')
    editor.linkIngredient(step, lineAt(editor, 0, 0).key)
    expect(step.text).toBe('Add the flour.')
    editor.linkIngredient(step, lineAt(editor, 1, 0).key)
    expect(step.text).toBe('Add the flour. (olive oil)')
    expect(step.links.map((link) => step.text.slice(link.start, link.start + link.length))).toEqual(['flour', 'olive oil'])
  })
})
