import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail } from '@/api'
import { clearOffline, readOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, findEntryNamed, findMenuButton, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog } from '@/test/queries'

const importId = '33333333-0000-4000-8000-000000000001'
const recipePath = `/api/households/${householdId}/recipes/${soupId}`
const listPath = `/api/households/${householdId}/recipes`

const makeImported = (version: number, kind: 'Url' | 'Text' = 'Url'): RecipeDetail => ({
  ...soup,
  version,
  provenance: {
    sourceUrl: kind === 'Url' ? 'https://www.recipes.example/lentil-soup' : null,
    method: 'JsonLd',
    importId,
    importedAt: '2026-12-08T10:00:01Z',
    parserVersion: 1,
    kind,
  },
})

let detail: RecipeDetail = soup
let listed = true
const answers = (extra: Record<string, () => Response> = {}) => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${recipePath}`]: () => Response.json(detail),
  [`GET ${listPath}`]: () => Response.json(listed ? [{ id: soupId, title: soup.title, createdAt: soup.createdAt }] : []),
  [`DELETE ${recipePath}`]: () => new Response(null, { status: 204 }),
  ...extra,
})

async function openRecipe(extra: Record<string, () => Response> = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(`/recipes/${soupId}`, answers(extra), true)
  await vi.waitFor(() => expect(app.root.textContent).toContain('Lentil soup'))
  return app
}

type App = Awaited<ReturnType<typeof openRecipe>>
const menuTrigger = (app: App) => findMenuButton(app.root, 'More for this recipe')!
const findInDialog = (label: string) =>
  [...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.includes(label)) as HTMLButtonElement
const openDialog = async (app: App) => {
  await chooseFromMenu(menuTrigger(app), 'Delete')
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
}
const deletes = (app: App) => app.requests.filter((r) => r.method === 'DELETE' && new URL(r.url).pathname === recipePath)

beforeEach(async () => {
  detail = soup
  listed = true
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('deleting a recipe', () => {
  it('is the last item of the recipe menu, after Edit and Versions, on any recipe', async () => {
    const app = await openRecipe()

    expect(app.button('Delete')).toBeUndefined()
    expect(app.button('Undo import')).toBeUndefined()
    await openMenu(menuTrigger(app))
    const names = [...document.body.querySelectorAll('[role="menuitem"]')].map((e) => e.textContent?.trim())
    expect(names).toContain('Versions')
    expect(names).toContain('Edit')
    expect(names.at(-1)).toBe('Delete')
  })

  it('asks plainly, with Cancel focused and the destructive button styled as destructive', async () => {
    const app = await openRecipe()

    await openDialog(app)

    expect(findDialog()!.textContent).toContain('Delete this recipe?')
    expect(findDialog()!.textContent).toContain('The recipe and its history are deleted for good.')
    expect(findDialog()!.getAttribute('aria-labelledby')).toBeTruthy()
    await vi.waitFor(() => expect(document.activeElement).toBe(findInDialog('Cancel')))
    expect(findInDialog('Delete recipe').className).toMatch(/error/)
  })

  it('says the saved page goes too for a recipe imported from a web address, and the pasted text for pasted text', async () => {
    detail = makeImported(1)
    const page = await openRecipe()
    await openDialog(page)
    expect(findDialog()!.textContent).toContain('The recipe, its history and the saved copy of the page are deleted for good.')
    page.unmount()

    detail = makeImported(1, 'Text')
    const text = await openRecipe()
    await openDialog(text)
    expect(findDialog()!.textContent).toContain('The recipe, its history and the pasted text are deleted for good.')
  })

  it('says how many times an edited recipe was edited', async () => {
    detail = makeImported(3)
    const app = await openRecipe()

    await openDialog(app)

    expect(findDialog()!.textContent).toContain('its history (2 edits)')
  })

  it('sends the request, then goes to the list with a message, the recipe gone from the list and the offline copies', async () => {
    const app = await openRecipe()
    expect(await readOffline(`recipe:${householdId}:${soupId}`)).toBeDefined()
    await app.router.push('/recipes')
    await app.settle()
    await app.router.push(`/recipes/${soupId}`)
    await vi.waitFor(() => expect(app.root.textContent).toContain('Lentil soup'))
    expect(await readOffline(`recipes:${householdId}`)).toBeDefined()
    listed = false

    await openDialog(app)
    findInDialog('Delete recipe').click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
    expect(deletes(app)).toHaveLength(1)
    await vi.waitFor(() => expect(readToasts()).toEqual(['“Lentil soup” was deleted.']))
    await vi.waitFor(() => expect(app.root.textContent).toContain('Add your first recipe'))
    expect(app.root.querySelector(`a[href="/recipes/${soupId}"]`)).toBeNull()
    expect(await readOffline(`recipe:${householdId}:${soupId}`)).toBeUndefined()
    const cachedList = (await readOffline<{ id: string }[]>(`recipes:${householdId}`)) ?? []
    expect(cachedList.some((r) => r.id === soupId)).toBe(false)
  })

  it('shows what the server refused with and keeps the recipe', async () => {
    const app = await openRecipe({ [`DELETE ${recipePath}`]: () => makeProblemResponse(404, 'no-such-recipe', 'There is no recipe with that id in this household.') })
    await openDialog(app)

    findInDialog('Delete recipe').click()

    await expectToast('There is no recipe with that id in this household.')
    expect(app.where().fullPath).toBe(`/recipes/${soupId}`)
  })

  it('cancels with Escape, sends nothing and returns focus to the action', async () => {
    const app = await openRecipe()
    await openDialog(app)

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(menuTrigger(app)))
    expect(deletes(app)).toHaveLength(0)
  })

  it('cancels with the Cancel button and returns focus to the action', async () => {
    const app = await openRecipe()
    await openDialog(app)

    findInDialog('Cancel').click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(menuTrigger(app)))
    expect(deletes(app)).toHaveLength(0)
  })

  it('is disabled with its reason while the recipe shows from the copy saved on the device', async () => {
    const online = await openRecipe()
    online.unmount()
    stubViewport(1360)
    stubContainerWidth(1120)
    const app = await mountRoutedApp(`/recipes/${soupId}`, { ...answers(), [`GET ${recipePath}`]: () => Promise.reject(new TypeError('x')) as never }, true)
    await vi.waitFor(() => expect(app.root.textContent).toContain('Showing the copy saved on this device'))

    await openMenu(menuTrigger(app))
    expect(findEntryNamed('Delete')!.hasAttribute('data-disabled')).toBe(true)
    expect(app.root.querySelector('[data-offline-needs]')!.textContent).toContain('delete')
  })
})
