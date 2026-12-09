import { describe, expect, it, vi } from 'vitest'
import { ApiProblem } from '@/api'
import { useDeleteRecipe, type DeleteTarget } from './useDeleteRecipe'

function setup(target: Partial<DeleteTarget> = {}, remove = vi.fn().mockResolvedValue(undefined)) {
  const forget = vi.fn().mockResolvedValue(undefined)
  return { remove, forget, deleting: useDeleteRecipe({ recipeId: 'recipe-1', edits: 0, ...target }, { remove, forget }) }
}

describe('what the confirmation says', () => {
  it('names the recipe and its history for a recipe written by hand', () => {
    expect(setup().deleting.warning.value).toBe('This deletes the recipe and its history. This cannot be undone.')
  })

  it('adds the saved copy of the page for a recipe imported from a web address', () => {
    expect(setup({ kept: 'page' }).deleting.warning.value).toBe(
      'This deletes the recipe, its history and the saved copy of the page. This cannot be undone.',
    )
  })

  it('adds the pasted text for a recipe imported from pasted text', () => {
    expect(setup({ kept: 'text' }).deleting.warning.value).toContain('the recipe, its history and the pasted text.')
  })

  it('says how many times the recipe was edited', () => {
    expect(setup({ edits: 1 }).deleting.warning.value).toContain('edited once after it was first saved')
    expect(setup({ edits: 3 }).deleting.warning.value).toContain('edited 3 times after it was first saved')
  })
})

describe('deleting', () => {
  it('asks the server, forgets the offline copies and closes', async () => {
    const { remove, forget, deleting } = setup()
    deleting.ask()

    expect(await deleting.confirm()).toBe(true)

    expect(remove).toHaveBeenCalledWith('recipe-1')
    expect(forget).toHaveBeenCalledWith('recipe-1')
    expect(deleting.open.value).toBe(false)
  })

  it('keeps the dialog open with the server’s reason when it refuses, and forgets nothing', async () => {
    const refusal = new ApiProblem(404, { type: 'urn:kungfood:problem:no-such-recipe', title: 'x', status: 404, detail: 'Gone already.' })
    const { forget, deleting } = setup({}, vi.fn().mockRejectedValue(refusal))
    deleting.ask()

    expect(await deleting.confirm()).toBe(false)

    expect(deleting.open.value).toBe(true)
    expect(deleting.problem.value).toBe('Gone already.')
    expect(forget).not.toHaveBeenCalled()
  })

  it('says deleting needs a connection when the server cannot be reached', async () => {
    const { deleting } = setup({}, vi.fn().mockRejectedValue(new TypeError('Failed to fetch')))
    deleting.ask()

    await deleting.confirm()

    expect(deleting.problem.value).toBe('Deleting a recipe needs a connection. Try again when you are back online.')
  })

  it('does nothing when cancelled and forgets an earlier problem when asked again', async () => {
    const { remove, deleting } = setup({}, vi.fn().mockRejectedValue(new TypeError('x')))
    deleting.ask()
    await deleting.confirm()

    deleting.cancel()
    expect(deleting.open.value).toBe(false)
    deleting.ask()

    expect(deleting.problem.value).toBeNull()
    expect(remove).toHaveBeenCalledTimes(1)
  })
})
