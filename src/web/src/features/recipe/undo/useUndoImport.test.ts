import { describe, expect, it, vi } from 'vitest'
import { ApiProblem, type ImportDetail } from '@/api'
import { useUndoImport } from './useUndoImport'

const target = { importId: 'import-1', recipeId: 'recipe-1', edits: 0 }
const undone = { state: 'Undone' } as ImportDetail
const hasEdits = (edits: number) =>
  new ApiProblem(409, { type: 'urn:kungfood:problem:import-has-edits', title: 'x', status: 409, detail: 'Edited.', edits } as never)

function setup(edits = 0, undo = vi.fn().mockResolvedValue(undone)) {
  const forget = vi.fn().mockResolvedValue(undefined)
  return { undo, forget, undoing: useUndoImport({ ...target, edits }, { undo, forget }) }
}

describe('what the confirmation says', () => {
  it('names the recipe and the saved page for a recipe that was never edited', () => {
    const { undoing } = setup(0)
    expect(undoing.warning.value).toBe('This removes the recipe and the saved copy of the page.')
    expect(undoing.confirmLabel.value).toBe('Undo import')
  })

  it('says how many edits will be lost for an edited recipe, and the button says so too', () => {
    expect(setup(1).undoing.warning.value).toContain('edited once')
    expect(setup(1).undoing.confirmLabel.value).toBe('Remove the recipe and lose the edit')
    expect(setup(3).undoing.warning.value).toContain('edited 3 times')
    expect(setup(3).undoing.confirmLabel.value).toBe('Remove the recipe and lose 3 edits')
  })
})

describe('undoing', () => {
  it('asks without the confirmation when the client knows the recipe is unedited, then forgets the recipe', async () => {
    const { undo, forget, undoing } = setup(0)
    undoing.ask()

    expect(await undoing.confirm()).toBe(true)

    expect(undo).toHaveBeenCalledWith('import-1', false)
    expect(forget).toHaveBeenCalledWith('recipe-1')
    expect(undoing.open.value).toBe(false)
  })

  it('sends the confirmation when the client knows the recipe was edited', async () => {
    const { undo, undoing } = setup(2)
    undoing.ask()

    await undoing.confirm()

    expect(undo).toHaveBeenCalledWith('import-1', true)
  })

  it('switches to the edited wording and stays open when the server says it was edited meanwhile, then asks again with the confirmation', async () => {
    const undo = vi.fn().mockRejectedValueOnce(hasEdits(2)).mockResolvedValueOnce(undone)
    const { forget, undoing } = setup(0, undo)
    undoing.ask()

    expect(await undoing.confirm()).toBe(false)

    expect(undoing.open.value).toBe(true)
    expect(undoing.problem.value).toBeNull()
    expect(undoing.warning.value).toContain('edited 2 times')
    expect(undoing.confirmLabel.value).toBe('Remove the recipe and lose 2 edits')
    expect(forget).not.toHaveBeenCalled()

    expect(await undoing.confirm()).toBe(true)
    expect(undo).toHaveBeenLastCalledWith('import-1', true)
  })

  it('keeps the dialog open with the server’s reason when something else refuses, and forgets nothing', async () => {
    const refusal = new ApiProblem(409, { type: 'urn:kungfood:problem:import-not-saved', title: 'x', status: 409, detail: 'Already undone.' })
    const { forget, undoing } = setup(0, vi.fn().mockRejectedValue(refusal))
    undoing.ask()

    expect(await undoing.confirm()).toBe(false)

    expect(undoing.open.value).toBe(true)
    expect(undoing.problem.value).toBe('Already undone.')
    expect(forget).not.toHaveBeenCalled()
  })

  it('says undoing needs a connection when the server cannot be reached', async () => {
    const { undoing } = setup(0, vi.fn().mockRejectedValue(new TypeError('Failed to fetch')))
    undoing.ask()

    await undoing.confirm()

    expect(undoing.problem.value).toBe('Undoing an import needs a connection. Try again when you are back online.')
  })

  it('does nothing when cancelled and starts from the known wording when asked again', async () => {
    const undo = vi.fn().mockRejectedValue(hasEdits(1))
    const { undoing } = setup(0, undo)
    undoing.ask()
    await undoing.confirm()

    undoing.cancel()
    expect(undoing.open.value).toBe(false)
    undoing.ask()

    expect(undoing.warning.value).toBe('This removes the recipe and the saved copy of the page.')
  })
})
