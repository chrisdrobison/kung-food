import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail } from '@/api'
import { clearOffline, readOffline } from '@/features/offline/offlineStore'
import { cook, problem } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const importId = '33333333-0000-4000-8000-000000000001'
const recipePath = `/api/households/${householdId}/recipes/${soupId}`
const listPath = `/api/households/${householdId}/recipes`
const undoPath = `/api/households/${householdId}/imports/${importId}/undo`

const imported = (version: number): RecipeDetail => ({
  ...soup,
  version,
  provenance: {
    sourceUrl: 'https://www.recipes.example/lentil-soup',
    method: 'JsonLd',
    importId,
    importedAt: '2026-12-08T10:00:01Z',
    parserVersion: 1,
  },
})

const undoneImport = {
  id: importId,
  url: 'https://recipes.example/lentil-soup',
  state: 'Undone',
  startedBy: cook.id,
  startedAt: '2026-12-08T10:00:00Z',
  undoneAt: '2026-12-08T11:00:00Z',
  failure: null,
  snapshot: null,
  draft: null,
  recipeId: null,
}

let version = 1
let listed = true
const answers = (extra: Record<string, () => Response> = {}) => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${recipePath}`]: () => Response.json(imported(version)),
  [`GET ${listPath}`]: () => Response.json(listed ? [{ id: soupId, title: soup.title, createdAt: soup.createdAt }] : []),
  [`POST ${undoPath}`]: () => Response.json(undoneImport),
  ...extra,
})

async function openRecipe(extra: Record<string, () => Response> = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(`/recipes/${soupId}`, answers(extra), true)
  await vi.waitFor(() => expect(app.root.textContent).toContain('Imported from'))
  return app
}

type App = Awaited<ReturnType<typeof openRecipe>>
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const undoButton = (app: App) => app.button('Undo import')
const inDialog = (label: string) =>
  [...dialog()!.querySelectorAll('button')].find((b) => b.textContent?.includes(label)) as HTMLButtonElement
const openDialog = async (app: App) => {
  undoButton(app).focus()
  undoButton(app).click()
  await vi.waitFor(() => expect(dialog()).not.toBeNull())
}
const posts = (app: App) => app.requests.filter((r) => r.method === 'POST' && new URL(r.url).pathname === undoPath)

beforeEach(async () => {
  version = 1
  listed = true
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('undoing the import of a recipe', () => {
  it('offers the action only on an imported recipe', async () => {
    stubViewport(1360)
    stubContainerWidth(1120)
    const app = await mountRoutedApp(`/recipes/${soupId}`, answers({ [`GET ${recipePath}`]: () => Response.json(soup) }), true)
    await vi.waitFor(() => expect(app.root.textContent).toContain('Lentil soup'))

    expect(app.button('Undo import')).toBeUndefined()
  })

  it('asks plainly for an unedited recipe, with Cancel focused and the destructive button styled as destructive', async () => {
    const app = await openRecipe()

    await openDialog(app)

    expect(dialog()!.textContent).toContain('This removes the recipe and the saved copy of the page.')
    expect(dialog()!.getAttribute('aria-labelledby')).toBeTruthy()
    await vi.waitFor(() => expect(document.activeElement).toBe(inDialog('Cancel')))
    expect(inDialog('Undo import').className).toMatch(/error/)
  })

  it('sends the request without the confirmation, then goes to the list with a message, the recipe gone from the list and the offline copies', async () => {
    const app = await openRecipe()
    expect(await readOffline(`recipe:${householdId}:${soupId}`)).toBeDefined()
    await app.router.push('/recipes')
    await app.settle()
    await app.router.push(`/recipes/${soupId}`)
    await vi.waitFor(() => expect(app.root.textContent).toContain('Imported from'))
    expect(await readOffline(`recipes:${householdId}`)).toBeDefined()
    listed = false

    await openDialog(app)
    inDialog('Undo import').click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
    expect(await posts(app)[0]!.json()).toEqual({ confirmLosingEdits: false })
    await vi.waitFor(() => expect(app.root.querySelector('[data-list-notice]')?.textContent).toContain('The import was undone.'))
    expect(app.root.querySelector('[data-list-notice]')!.textContent).toContain('Lentil soup')
    await vi.waitFor(() => expect(app.root.textContent).toContain('No recipes yet'))
    expect(app.root.querySelector(`a[href="/recipes/${soupId}"]`)).toBeNull()
    expect(await readOffline(`recipe:${householdId}:${soupId}`)).toBeUndefined()
    const cachedList = (await readOffline<{ id: string }[]>(`recipes:${householdId}`)) ?? []
    expect(cachedList.some((r) => r.id === soupId)).toBe(false)
  })

  it('tells an edited recipe’s member how many edits will be lost, and sends the confirmation', async () => {
    version = 3
    const app = await openRecipe()

    await openDialog(app)

    expect(dialog()!.textContent).toContain('edited 2 times')
    inDialog('Remove the recipe and lose 2 edits').click()
    await vi.waitFor(() => expect(posts(app)).toHaveLength(1))
    expect(await posts(app)[0]!.json()).toEqual({ confirmLosingEdits: true })
  })

  it('switches to the edited wording when someone edited it meanwhile and asks again', async () => {
    let refuse = true
    const app = await openRecipe({
      [`POST ${undoPath}`]: () => {
        if (!refuse) return Response.json(undoneImport)
        refuse = false
        return Response.json(
          { type: 'urn:kungfood:problem:import-has-edits', title: 'x', status: 409, detail: 'Edited.', edits: 1 },
          { status: 409, headers: { 'Content-Type': 'application/problem+json' } },
        )
      },
    })
    await openDialog(app)

    inDialog('Undo import').click()
    await vi.waitFor(() => expect(dialog()!.textContent).toContain('edited once'))

    expect(app.where().fullPath).toBe(`/recipes/${soupId}`)
    inDialog('Remove the recipe and lose the edit').click()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
    expect((await Promise.all(posts(app).map((r) => r.json()))).map((b) => b.confirmLosingEdits)).toEqual([false, true])
  })

  it('shows what the server refused with and keeps the recipe', async () => {
    const app = await openRecipe({ [`POST ${undoPath}`]: () => problem(409, 'import-not-saved', 'The import has no saved recipe to undo.') })
    await openDialog(app)

    inDialog('Undo import').click()

    await vi.waitFor(() => expect(dialog()!.textContent).toContain('The import has no saved recipe to undo.'))
    expect(app.where().fullPath).toBe(`/recipes/${soupId}`)
  })

  it('cancels with Escape, sends nothing and returns focus to the action', async () => {
    const app = await openRecipe()
    await openDialog(app)

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))

    await vi.waitFor(() => expect(dialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(undoButton(app)))
    expect(posts(app)).toHaveLength(0)
  })

  it('cancels with the Cancel button and returns focus to the action', async () => {
    const app = await openRecipe()
    await openDialog(app)

    inDialog('Cancel').click()

    await vi.waitFor(() => expect(dialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(undoButton(app)))
    expect(posts(app)).toHaveLength(0)
  })

  it('is disabled with its reason while the recipe shows from the copy saved on the device', async () => {
    const online = await openRecipe()
    online.unmount()
    stubViewport(1360)
    stubContainerWidth(1120)
    const app = await mountRoutedApp(`/recipes/${soupId}`, { ...answers(), [`GET ${recipePath}`]: () => Promise.reject(new TypeError('x')) as never }, true)
    await vi.waitFor(() => expect(app.root.textContent).toContain('Showing the copy saved on this device'))

    expect(app.button('Undo import').disabled).toBe(true)
    expect(app.root.textContent).toContain('Undoing an import needs a connection.')
    expect(app.button('Undo import').getAttribute('aria-describedby')).toBe('undo-import-offline')
  })
})
