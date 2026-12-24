import { describe, expect, it } from 'vitest'
import { formatShownLine } from './describeLine'
import { createRecipeEditor } from './recipeEditor'

function createLine(text: string) {
  const editor = createRecipeEditor()
  const line = editor.draft.ingredientGroups[0]!.lines[0]!
  editor.setLineText(line, text)
  return { editor, line }
}

describe('a line at rest', () => {
  it.each([
    ['16 tbsp butter', '16 tbsp butter'],
    ['1/3 tsp salt', '⅓ tsp salt'],
    ['1 pint cherry tomatoes', '1 pt cherry tomatoes'],
    ['1 1/2 to 2 cups rice', '1½ to 2 cups rice'],
    ['1 cup rice', '1 cup rice'],
    ['0.35 l water', '0.35 L water'],
    ['5/7 cup rice', '5/7 cup rice'],
    ['1 to 2 onions, chopped', '1 to 2 onions, chopped'],
    ['a squeeze of lemon', 'a squeeze of lemon'],
  ])('reads %s as %s, never converted or rounded', (text, shown) => {
    expect(formatShownLine(createLine(text).line)).toBe(shown)
  })

  it('shows an amount that cannot be read as it was typed', () => {
    const { editor, line } = createLine('4 garlic')
    editor.setChip(line, 'quantity', 'lots')
    expect(formatShownLine(line)).toBe('lots garlic')
  })
})
