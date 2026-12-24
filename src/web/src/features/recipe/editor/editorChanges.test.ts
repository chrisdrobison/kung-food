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

  it('stores no unnamed group for a new heading that is blank when saving', () => {
    const editor = createRecipeEditor(soup)
    const group = editor.splitAt('ingredient', lineAt(editor, 0, 2).key)!
    editor.check(group.key)
    expect(names(editor)).toEqual(['Soup', 'Finish'])
    expect(texts(editor)[0]).toHaveLength(5)
  })

  it('brings no blank heading back that was open when the change was made', () => {
    const editor = createRecipeEditor(soup)
    const group = editor.splitAt('ingredient', lineAt(editor, 0, 2).key)!
    editor.addTag('Winter')
    editor.discardIfBlank('ingredient-heading', group.key)
    editor.undo()
    expect(names(editor)).toEqual(['Soup', 'Finish'])
    expect(editor.changes.value).toBe(0)
  })

  it('joins the lines back when a new heading is closed without a name', () => {
    const editor = createRecipeEditor(soup)
    const group = editor.splitAt('ingredient', lineAt(editor, 0, 2).key)!
    editor.discardIfBlank('ingredient-heading', group.key)
    expect(names(editor)).toEqual(['Soup', 'Finish'])
    expect(editor.changes.value).toBe(0)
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
