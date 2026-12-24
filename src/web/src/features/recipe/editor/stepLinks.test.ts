import { describe, expect, it } from 'vitest'
import type { RecipeDetail } from '@/api'
import { linkedSoup, soup } from '@/test/recipeFakes'
import { createRecipeEditor } from './recipeEditor'

const findLineKey = (editor: ReturnType<typeof createRecipeEditor>, id: string) =>
  editor.draft.ingredientGroups.flatMap((g) => g.lines).find((l) => l.id === id)!.key

function createEditor() {
  const editor = createRecipeEditor()
  const group = editor.draft.ingredientGroups[0]!
  editor.setLineText(group.lines[0]!, '2 eggs')
  editor.setLineText(editor.addLine(group), '1 cup flour')
  const step = editor.addStep(editor.draft.stepGroups[0]!)
  editor.setStepText(step, 'Whisk @e')
  return { editor, group, step }
}

describe('reading links from a recipe', () => {
  it('points each link at the draft of its line', () => {
    const editor = createRecipeEditor(linkedSoup)
    const steps = editor.draft.stepGroups[0]!.steps
    expect(steps[0]!.links).toEqual([{ lineKey: findLineKey(editor, 'oil'), start: 9, length: 3 }])
    expect(steps[1]!.links.map((l) => l.lineKey)).toEqual([findLineKey(editor, 'chilli'), findLineKey(editor, 'flour')])
  })

  it('opens a recipe cached before links existed, with no links', () => {
    const cached = JSON.parse(JSON.stringify(soup)) as RecipeDetail
    for (const group of cached.stepGroups) for (const step of group.steps) delete (step as { links?: unknown }).links
    const editor = createRecipeEditor(cached)
    expect(editor.draft.stepGroups[0]!.steps.every((s) => s.links.length === 0)).toBe(true)
    expect(editor.dirty.value).toBe(false)
  })

  it('is not dirty until a link changes', () => {
    const editor = createRecipeEditor(linkedSoup)
    expect(editor.dirty.value).toBe(false)
    editor.unlinkIngredient(editor.draft.stepGroups[0]!.steps[0]!, findLineKey(editor, 'oil'))
    expect(editor.dirty.value).toBe(true)
  })
})

describe('picking a line after an @', () => {
  it('lists the non-blank lines by food, filtered by what was typed after the @', () => {
    const { editor } = createEditor()
    editor.addLine(editor.draft.ingredientGroups[0]!)
    expect(editor.getMentionOptions({ start: 6, end: 8, query: '' }).map((o) => o.label)).toEqual(['eggs', 'flour'])
    expect(editor.getMentionOptions({ start: 6, end: 8, query: 'fl' }).map((o) => o.label)).toEqual(['flour'])
  })

  it('names a line with no food by its whole text', () => {
    const editor = createRecipeEditor(soup)
    expect(editor.getMentionOptions({ start: 0, end: 1, query: 'parsley' }).map((o) => o.label)).toEqual(['a handful of parsley, torn'])
  })

  it('puts the line name where the @ was, links it and keeps the other text', () => {
    const { editor, step } = createEditor()
    const eggs = editor.draft.ingredientGroups[0]!.lines[0]!

    const caret = editor.linkLine(step, { start: 6, end: 8, query: 'e' }, eggs.key)

    expect(step.text).toBe('Whisk eggs')
    expect(caret).toBe(10)
    expect(step.links).toEqual([{ lineKey: eggs.key, start: 6, length: 4 }])
  })

  it('moves the links after the @ and keeps the ones before it', () => {
    const { editor, step } = createEditor()
    const [eggs, flour] = editor.draft.ingredientGroups[0]!.lines
    editor.setStepText(step, 'Sift @f, then add eggs')
    step.links = [{ lineKey: eggs!.key, start: 18, length: 4 }]

    editor.linkLine(step, { start: 5, end: 7, query: 'f' }, flour!.key)

    expect(step.text).toBe('Sift flour, then add eggs')
    expect(step.links.map((l) => [l.lineKey, l.start, l.length])).toEqual([
      [flour!.key, 5, 5],
      [eggs!.key, 21, 4],
    ])
  })

  it('keeps links right as the text is edited, and drops the one that is edited inside', () => {
    const editor = createRecipeEditor(linkedSoup)
    const step = editor.draft.stepGroups[0]!.steps[1]!
    editor.setStepText(step, 'Then add chilli and flour.')
    expect(step.links.map((l) => l.start)).toEqual([9, 20])
    editor.setStepText(step, 'Then add chili and flour.')
    expect(step.links.map((l) => l.lineKey)).toEqual([findLineKey(editor, 'flour')])
    expect(step.text).toBe('Then add chili and flour.')
  })

  it('removes only the link, never the text', () => {
    const editor = createRecipeEditor(linkedSoup)
    const step = editor.draft.stepGroups[0]!.steps[0]!
    editor.unlinkIngredient(step, step.links[0]!.lineKey)
    expect(step.links).toEqual([])
    expect(step.text).toBe('Warm the oil.')
  })
})

describe('deleting a line a step links', () => {
  it('keeps the step text and loses the link, in every step', () => {
    const editor = createRecipeEditor(linkedSoup)
    const group = editor.draft.ingredientGroups[0]!
    const flour = group.lines.find((l) => l.id === 'flour')!

    editor.removeLine(group, flour)

    const [first, second] = editor.draft.stepGroups[0]!.steps
    expect(second!.text).toBe('Add chilli and flour.')
    expect(second!.links.map((l) => l.lineKey)).toEqual([findLineKey(editor, 'chilli')])
    expect(first!.links).toHaveLength(1)
    expect(editor.dirty.value).toBe(true)
  })

  it('sends the step with its text and no link', () => {
    const editor = createRecipeEditor(linkedSoup)
    const group = editor.draft.ingredientGroups[1]!
    editor.removeLine(group, group.lines[0]!)

    const sent = editor.toUpdatedRecipe().stepGroups!
    expect(sent[0]!.steps![0]).toEqual({ id: 'a', text: 'Warm the oil.', links: [] })
  })

  it('drops the link to a line that was emptied by the time of saving', () => {
    const editor = createRecipeEditor(linkedSoup)
    const oil = editor.draft.ingredientGroups[1]!.lines[0]!
    editor.setLineText(oil, '')
    expect(editor.check()).toEqual([])
    expect(editor.draft.stepGroups[0]!.steps[0]!.links).toEqual([])
  })

  it('keeps a link when its line moves to another group', () => {
    const editor = createRecipeEditor(linkedSoup)
    const oil = editor.draft.ingredientGroups[1]!.lines[0]!
    editor.moveLine(oil, editor.draft.ingredientGroups[0]!, 0)
    expect(editor.draft.stepGroups[0]!.steps[0]!.links).toHaveLength(1)
    expect(editor.toUpdatedRecipe().stepGroups![0]!.steps![0]!.links).toEqual([{ lineId: 'oil', lineRef: null, start: 9, length: 3 }])
  })
})

describe('saving links', () => {
  it('sends lineId for a line the recipe has and no ref for it', () => {
    const editor = createRecipeEditor(linkedSoup)
    const body = editor.toUpdatedRecipe()
    expect(body.stepGroups![0]!.steps![1]!.links).toEqual([
      { lineId: 'chilli', lineRef: null, start: 4, length: 6 },
      { lineId: 'flour', lineRef: null, start: 15, length: 5 },
    ])
    expect(body.ingredientGroups![0]!.lines![0]).not.toHaveProperty('ref')
  })

  it('names a link to a new line by lineRef and sends the same ref on that line', () => {
    const { editor, step } = createEditor()
    const eggs = editor.draft.ingredientGroups[0]!.lines[0]!
    editor.linkLine(step, { start: 6, end: 8, query: 'e' }, eggs.key)

    const created = editor.toNewRecipe()
    expect(created.stepGroups![0]!.steps![0]).toEqual({ text: 'Whisk eggs', links: [{ lineId: null, lineRef: eggs.key, start: 6, length: 4 }] })
    expect(created.ingredientGroups![0]!.lines![0]).toMatchObject({ text: '2 eggs', ref: eggs.key })
    expect(created.ingredientGroups![0]!.lines![1]).not.toHaveProperty('ref')
  })

  it('sends a new line added to a saved recipe by ref in an update', () => {
    const editor = createRecipeEditor(soup)
    const group = editor.draft.ingredientGroups[0]!
    const added = editor.addLine(group)
    editor.setLineText(added, '1 cup rice')
    const step = editor.draft.stepGroups[0]!.steps[0]!
    editor.setStepText(step, 'Warm @r')
    editor.linkLine(step, { start: 5, end: 7, query: 'r' }, added.key)

    const body = editor.toUpdatedRecipe()
    expect(body.stepGroups![0]!.steps![0]).toMatchObject({ id: 'a', text: 'Warm rice', links: [{ lineId: null, lineRef: added.key, start: 5, length: 4 }] })
    expect(body.ingredientGroups![0]!.lines![5]).toMatchObject({ id: null, ref: added.key })
  })
})
