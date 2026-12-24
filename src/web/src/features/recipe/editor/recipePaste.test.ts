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
  it('creates ten parsed lines in order', () => {
    const { editor, group, line } = start()
    expect(editor.paste(group, line, ten)).toEqual({ lines: 10, groups: 0 })
    expect(group.lines.map((l) => l.text)).toEqual(ten.split('\n'))
    expect(group.lines[0]!.chips).toEqual({ quantity: '1', unit: 'cup', food: 'item1', note: '' })
    expect(group.lines[9]!.readable).toBe(true)
  })

  it('reuses a blank line in the middle of a group instead of leaving it behind', () => {
    const { editor, group, line } = start()
    editor.setLineText(line, 'salt')
    const middle = editor.addLine(group)
    editor.setLineText(editor.addLine(group), 'pepper')
    editor.paste(group, middle, '2 eggs\n3 tbsp oil')
    expect(group.lines.map((l) => l.text)).toEqual(['salt', '2 eggs', '3 tbsp oil', 'pepper'])
    expect(group.lines[1]!.key).toBe(middle.key)
  })

  it('inserts at the position of a filled line', () => {
    const { editor, group, line } = start()
    editor.setLineText(line, 'salt')
    editor.paste(group, line, '2 eggs\n3 tbsp oil')
    expect(group.lines.map((l) => l.text)).toEqual(['2 eggs', '3 tbsp oil', 'salt'])
  })

  it('makes each heading a group of the lines under it, after the group pasted into', () => {
    const { editor, group, line } = start()
    editor.addHeading('ingredient')
    editor.draft.ingredientGroups.push({ key: 'after', name: 'After', lines: [] })
    editor.paste(group, line, 'flour\nFor the sauce:\n2 tbsp oil\n1 garlic clove\nTOPPING\nbasil')
    expect(names(editor)).toEqual(['', 'For the sauce', 'TOPPING', 'After'])
    expect(texts(editor)).toEqual([['flour'], ['2 tbsp oil', '1 garlic clove'], ['basil'], []])
  })

  it('leaves the blank line alone when a heading comes first', () => {
    const { editor, group, line } = start()
    expect(editor.paste(group, line, 'Sauce:\n2 tbsp oil')).toEqual({ lines: 1, groups: 1 })
    expect(texts(editor)).toEqual([[''], ['2 tbsp oil']])
  })

  it('leaves a single line to the browser', () => {
    const { editor, group, line } = start()
    expect(editor.paste(group, line, '2 eggs\n  \n')).toBeNull()
    expect(editor.changes.value).toBe(0)
    expect(texts(editor)).toEqual([['']])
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
  it('takes it back as one change, lines, groups and links together', () => {
    const { editor, group, line } = start()
    editor.paste(group, line, 'flour\nSauce:\n2 tbsp oil\nTopping:\nbasil')
    expect(editor.changes.value).toBe(1)
    editor.undo(line.key)
    expect(texts(editor)).toEqual([['']])
    expect(names(editor)).toEqual([''])
    expect(editor.dirty.value).toBe(false)
  })
})
