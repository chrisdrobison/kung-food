import { describe, expect, it } from 'vitest'
import { createRecipeEditor, type RecipeEditor } from './recipeEditor'

const ten = Array.from({ length: 10 }, (_, i) => `${i + 1} cup item${i + 1}`).join('\n')

function start() {
  const editor = createRecipeEditor()
  const group = editor.draft.ingredientGroups[0]!
  return { editor, group, line: group.lines[0]! }
}

const texts = (editor: RecipeEditor) => editor.draft.ingredientGroups.map((g) => g.lines.map((l) => l.text))
const names = (editor: RecipeEditor) => editor.draft.ingredientGroups.map((g) => g.name)

describe('pasting a block into an ingredient line', () => {
  it('creates ten parsed lines in order and keeps one blank line last', () => {
    const { editor, group, line } = start()
    expect(editor.paste(group, line, ten)).toEqual({ lines: 10, groups: 0 })
    expect(group.lines).toHaveLength(11)
    expect(group.lines.slice(0, 10).map((l) => l.text)).toEqual(ten.split('\n'))
    expect(group.lines[0]!.chips).toEqual({ quantity: '1', unit: 'cup', food: 'item1', note: '' })
    expect(group.lines[9]!.readable).toBe(true)
    expect(editor.isPlaceholderLine(group, group.lines[10]!)).toBe(true)
  })

  it('reuses a blank line in the middle of a group instead of leaving it behind', () => {
    const { editor, group, line } = start()
    editor.setLineText(line, 'salt')
    const middle = editor.addLine(group)
    editor.setLineText(editor.addLine(group), 'pepper')
    editor.addLine(group)
    editor.paste(group, middle, '2 eggs\n3 tbsp oil')
    expect(group.lines.map((l) => l.text)).toEqual(['salt', '2 eggs', '3 tbsp oil', 'pepper', ''])
    expect(group.lines[1]).toBe(middle)
  })

  it('inserts at the position of a filled line', () => {
    const { editor, group, line } = start()
    editor.setLineText(line, 'salt')
    editor.addLine(group)
    editor.paste(group, line, '2 eggs\n3 tbsp oil')
    expect(group.lines.map((l) => l.text)).toEqual(['2 eggs', '3 tbsp oil', 'salt', ''])
  })

  it('makes each heading a group of the lines under it, after the group pasted into', () => {
    const { editor, group, line } = start()
    editor.addIngredientGroup()
    editor.paste(group, line, 'flour\nFor the sauce:\n2 tbsp oil\n1 garlic clove\nTOPPING\nbasil')
    expect(names(editor)).toEqual(['', 'For the sauce', 'TOPPING', ''])
    expect(texts(editor)).toEqual([['flour', ''], ['2 tbsp oil', '1 garlic clove', ''], ['basil', ''], ['']])
  })

  it('starts with a heading when nothing precedes it and leaves the blank line alone', () => {
    const { editor, group, line } = start()
    expect(editor.paste(group, line, 'Sauce:\n2 tbsp oil')).toEqual({ lines: 1, groups: 1 })
    expect(texts(editor)).toEqual([[''], ['2 tbsp oil', '']])
    expect(group.lines[0]).toBe(line)
  })

  it('leaves a single line to the browser', () => {
    const { editor, group, line } = start()
    expect(editor.paste(group, line, '2 eggs\n  \n')).toBeNull()
    expect(editor.pasted.value).toBeNull()
    expect(texts(editor)).toEqual([['']])
  })

  it('makes the editor dirty', () => {
    const { editor, group, line } = start()
    editor.paste(group, line, ten)
    expect(editor.dirty.value).toBe(true)
  })

  it('saves the pasted lines with their parts', () => {
    const { editor, group, line } = start()
    editor.paste(group, line, 'Sauce:\n1 1/2 cups flour, sifted\n2 eggs')
    const sauce = editor.toNewRecipe().ingredientGroups![1]!
    expect(sauce.name).toBe('Sauce')
    expect(sauce.lines![0]).toMatchObject({ text: '1 1/2 cups flour, sifted', unit: 'cup', food: 'flour', note: 'sifted' })
  })
})

describe('undoing a paste', () => {
  it('removes the lines and groups it created together', () => {
    const { editor, group, line } = start()
    editor.paste(group, line, 'flour\nSauce:\n2 tbsp oil\nTopping:\nbasil')
    expect(editor.undoPaste()).toEqual({ lines: 3, groups: 2 })
    expect(texts(editor)).toEqual([['']])
    expect(names(editor)).toEqual([''])
    expect(editor.pasted.value).toBeNull()
  })

  it('restores the blank line the paste replaced, chips included', () => {
    const { editor, group, line } = start()
    editor.setLineText(line, 'salt')
    const middle = editor.addLine(group)
    editor.addLine(group)
    editor.paste(group, middle, '2 eggs\n3 tbsp oil')
    editor.setChip(middle, 'food', 'duck eggs')
    editor.undoPaste()
    expect(group.lines.map((l) => l.text)).toEqual(['salt', '', ''])
    expect(middle).toMatchObject({ text: '', readable: false, corrected: false, chips: { food: '' } })
  })

  it('discards edits made to pasted lines but keeps other edits', () => {
    const { editor, group, line } = start()
    editor.paste(group, line, 'flour\nSauce:\n2 tbsp oil')
    editor.setLineText(editor.draft.ingredientGroups[1]!.lines[0]!, '5 tbsp oil')
    editor.set(editor.draft, 'title', 'Soup')
    const step = editor.draft.stepGroups[0]!.steps[0]!
    editor.set(step, 'text', 'Stir')
    editor.undoPaste()
    expect(texts(editor)).toEqual([['']])
    expect(editor.draft.title).toBe('Soup')
    expect(step.text).toBe('Stir')
  })

  it('keeps a line the member moved into a pasted group', () => {
    const { editor, group, line } = start()
    editor.setLineText(line, 'salt')
    editor.paste(group, editor.addLine(group), 'Sauce:\n2 tbsp oil')
    editor.moveLine(line, editor.draft.ingredientGroups[1]!, 0)
    editor.undoPaste()
    expect(texts(editor)).toEqual([['salt', '']])
  })

  it('undoes only the last paste', () => {
    const { editor, group, line } = start()
    editor.paste(group, line, 'a\nb')
    editor.paste(group, group.lines[2]!, 'c\nd')
    editor.undoPaste()
    expect(group.lines.map((l) => l.text)).toEqual(['a', 'b', ''])
    expect(editor.undoPaste()).toBeNull()
  })

  it('does nothing when there is nothing to undo', () => {
    expect(createRecipeEditor().undoPaste()).toBeNull()
  })
})

describe('the paste notice', () => {
  it('replaces the earlier one on the next paste', () => {
    const { editor, group, line } = start()
    editor.paste(group, line, 'a\nb')
    editor.paste(group, group.lines[2]!, 'Sauce:\nc\nd')
    expect(editor.pasted.value).toEqual({ lines: 2, groups: 1 })
  })

  it('goes when the recipe is saved or checked for saving', () => {
    const { editor, group, line } = start()
    editor.paste(group, line, 'a\nb')
    editor.markSaved()
    expect(editor.pasted.value).toBeNull()
    editor.paste(group, group.lines[2]!, 'c\nd')
    editor.check()
    expect(editor.pasted.value).toBeNull()
  })

  it('allows undo from the keyboard until something else is typed', () => {
    const { editor, group, line } = start()
    editor.paste(group, line, 'a\nb')
    expect(editor.pastedIsFresh.value).toBe(true)
    editor.setLineText(group.lines[0]!, 'aa')
    expect(editor.pastedIsFresh.value).toBe(false)
    expect(editor.pasted.value).not.toBeNull()
  })

  it('drops a step link to a pasted line when the paste is undone, and keeps the step text', () => {
    const { editor, group, line } = start()
    editor.paste(group, line, '1 cup flour\n2 eggs')
    const step = editor.draft.stepGroups[0]!.steps[0]!
    editor.setStepText(step, 'Beat @e')
    editor.linkLine(step, { start: 5, end: 7, query: 'e' }, group.lines[1]!.key)
    expect(step.links).toHaveLength(1)
    editor.undoPaste()
    expect(step.text).toBe('Beat eggs')
    expect(step.links).toEqual([])
  })
})
