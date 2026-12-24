import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail, RecipeUpdate } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, findMenuButton, findMenuEntries, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { pressAndWait } from '@/test/pressAndWait'
import { household, householdId, pizzaWithDough, soup, soupId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, findRequests, readText } from '@/test/queries'
import { makeCookbookItem } from '@/test/cookbookFakes'

const base = `/api/households/${householdId}`
const bakeId = '44444444-0000-4000-8000-000000000001'
const breadId = '55555555-0000-4000-8000-000000000001'
const bookPath = `${base}/shared-cookbooks/${bakeId}`
const recipePath = `${bookPath}/recipes/${soupId}`
const readOnly = 'Your household can read this cookbook, not change it.'

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, (request: Request) => Response | Promise<Response>>

const makeRefusalResponse = (status: number, slug: string, detail: string, extra: object = {}) =>
  Response.json({ type: `urn:kungfood:problem:${slug}`, title: slug, status, detail, ...extra }, { status, headers: { 'Content-Type': 'application/problem+json' } })

let role: 'Viewer' | 'Commenter' | 'Editor'
let apps: App[]

const openSharedRecipe = (): RecipeDetail => ({ ...soup, tags: undefined })

const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/cookbooks`]: () => Response.json([]),
  [`GET ${base}/shared-cookbooks`]: () => Response.json([]),
  [`GET ${bookPath}`]: () =>
    Response.json({ id: bakeId, name: 'Sunday lunches', householdName: "Casey Cook's household", role, recipes: [makeCookbookItem(soupId, 'Lentil soup'), makeCookbookItem(breadId, 'Soda bread')], sections: [] }),
  [`GET ${recipePath}`]: () => Response.json(openSharedRecipe()),
  ...extra,
})

async function open(path: string, extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(path, buildAnswerRoutes(extra), true)
  apps.push(app)
  return app
}

const altDown = (el: HTMLElement) => el.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', altKey: true, bubbles: true, cancelable: true }))

beforeEach(async () => {
  role = 'Editor'
  apps = []
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  for (const app of apps) {
    app.stop()
    app.unmount()
  }
  vi.restoreAllMocks()
  document.body.innerHTML = ''
})

describe('a shared cookbook for an editor', () => {
  it('has Change order and Remove in its menu and a Remove from cookbook menu on each card', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2))

    await openMenu(findMenuButton(app.root, 'More for this cookbook')!)
    expect(findMenuEntries().map((e) => readText(e))).toEqual(['Change order', 'Remove'])
    document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }))
    expect(app.root.querySelectorAll('[data-recipe-menu]')).toHaveLength(2)
  })

  it('does not offer Change order for a cookbook with one recipe', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, {
      [`GET ${bookPath}`]: () => Response.json({ id: bakeId, name: 'Sunday lunches', householdName: "Casey Cook's household", role, recipes: [makeCookbookItem(soupId, 'Lentil soup')], sections: [] }),
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())

    await openMenu(findMenuButton(app.root, 'More for this cookbook')!)

    expect(findMenuEntries().map((e) => readText(e))).toEqual(['Remove'])
  })

  it('asks before removing a recipe, with its words, and sends nothing on Cancel', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())

    await chooseFromMenu(findMenuButton(app.root, 'More for Lentil soup')!, 'Remove from cookbook')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())

    expect(readText(findDialog()!.querySelector('h2, [role="heading"]'))).toBe('Remove “Lentil soup”?')
    expect(readText(findDialog()!.querySelector('[data-take-out-warning]'))).toBe("You cannot add it back. Casey Cook's household keeps the recipe.")
    ;[...findDialog()!.querySelectorAll('button')].find((b) => readText(b) === 'Cancel')!.click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(findRequests(app, 'DELETE', `${recipePath}`)).toHaveLength(0)
    expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2)
  })

  it('removes the recipe once confirmed', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`DELETE ${recipePath}`]: () => new Response(null, { status: 204 }) })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())
    await chooseFromMenu(findMenuButton(app.root, 'More for Lentil soup')!, 'Remove from cookbook')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())

    findDialog()!.querySelector<HTMLButtonElement>('[data-take-out-confirm]')!.click()

    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(1))
    expect(findRequests(app, 'DELETE', recipePath)).toHaveLength(1)
    expect(readText(app.root.querySelector('h1'))).toBe('Sunday lunches 1')
    await vi.waitFor(() => expect(document.activeElement?.getAttribute('aria-label')).toBe('More for Soda bread'))
  })

  it('shows the server\'s sentence and keeps the recipe when the role was taken away', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`DELETE ${recipePath}`]: () => makeRefusalResponse(403, 'cookbook-read-only', readOnly) })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())
    await chooseFromMenu(findMenuButton(app.root, 'More for Lentil soup')!, 'Remove from cookbook')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())

    findDialog()!.querySelector<HTMLButtonElement>('[data-take-out-confirm]')!.click()

    await expectToast(readOnly)
    expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2)
  })

  it('sends the new order when a recipe is moved in Change order', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`PUT ${bookPath}/order`]: () => new Response(null, { status: 204 }) })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())
    await chooseFromMenu(findMenuButton(app.root, 'More for this cookbook')!, 'Change order')
    await vi.waitFor(() => expect(app.root.querySelector('[data-order-done]')).not.toBeNull())

    altDown(app.root.querySelectorAll<HTMLElement>('[data-cookbook-recipe] [data-sort-handle]')[0]!)

    await vi.waitFor(() => expect(findRequests(app, 'PUT', `${bookPath}/order`)).toHaveLength(1))
    expect(await findRequests(app, 'PUT', `${bookPath}/order`)[0]!.json()).toEqual({ recipeIds: [breadId, soupId], sections: [] })
    expect(readText(app.root.querySelector('[data-cookbook-announcement]'))).toBe('Lentil soup moved to position 2 of 2.')
  })

  it('gives the order a time limit, so one with no answer does not hold back later changes', async () => {
    const limit = new AbortController()
    let sent: Request | undefined
    const app = await open(`/cookbooks/shared/${bakeId}`, {
      [`PUT ${bookPath}/order`]: (request) => {
        sent = request
        return new Response(null, { status: 204 })
      },
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())
    await chooseFromMenu(findMenuButton(app.root, 'More for this cookbook')!, 'Change order')
    await vi.waitFor(() => expect(app.root.querySelector('[data-order-done]')).not.toBeNull())
    const timeout = vi.spyOn(AbortSignal, 'timeout').mockReturnValue(limit.signal)

    altDown(app.root.querySelectorAll<HTMLElement>('[data-cookbook-recipe] [data-sort-handle]')[0]!)
    await vi.waitFor(() => expect(sent).toBeDefined())
    limit.abort()

    expect(timeout).toHaveBeenCalledWith(20_000)
    expect(sent!.signal.aborted).toBe(true)
  })

  it('puts the order back and shows the sentence when the role was taken away', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`PUT ${bookPath}/order`]: () => makeRefusalResponse(403, 'cookbook-read-only', readOnly) })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())
    await chooseFromMenu(findMenuButton(app.root, 'More for this cookbook')!, 'Change order')
    await vi.waitFor(() => expect(app.root.querySelector('[data-order-done]')).not.toBeNull())

    altDown(app.root.querySelectorAll<HTMLElement>('[data-cookbook-recipe] [data-sort-handle]')[0]!)

    await expectToast(readOnly)
    expect([...app.root.querySelectorAll('[data-cookbook-recipe] [data-recipe-title]')].map((e) => readText(e))).toEqual(['Lentil soup', 'Soda bread'])
  })
})

describe.each(['Viewer', 'Commenter'] as const)('a shared cookbook for a %s', (given) => {
  beforeEach(() => {
    role = given
  })

  it('shows no edit control on the cookbook, the cards or the recipe', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())

    expect(app.root.querySelector('[data-recipe-menu]')).toBeNull()
    await openMenu(findMenuButton(app.root, 'More for this cookbook')!)
    expect(findMenuEntries().map((e) => readText(e))).toEqual(['Remove'])
    document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }))

    const recipe = await open(`/cookbooks/shared/${bakeId}/recipes/${soupId}`)
    await vi.waitFor(() => expect(recipe.root.querySelector('[data-shared-recipe-page]')).not.toBeNull())
    expect(recipe.root.querySelector('[data-shared-recipe-edit]')).toBeNull()
  })

  it('opening the edit address shows the sentence and no editor', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}/recipes/${soupId}/edit`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-read-only]')).not.toBeNull())

    expect(readText(app.root.querySelector('[data-shared-read-only]'))).toBe(readOnly)
    expect(app.root.querySelector('[data-recipe-editor]')).toBeNull()
  })
})

describe('the shared recipe editor', () => {
  async function openRecipeEditor(extra: Answers = {}) {
    const app = await open(`/cookbooks/shared/${bakeId}/recipes/${soupId}`, extra)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe-edit]')).not.toBeNull())
    ;(app.root.querySelector('[data-shared-recipe-edit]') as HTMLElement).click()
    await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-editor]')).not.toBeNull())
    return app
  }

  const save = (app: App) => pressAndWait(app.button('Save recipe'))

  it('opens from Edit at its address, with the one line, and without the photo and tags', async () => {
    const app = await openRecipeEditor()

    expect(app.where().fullPath).toBe(`/cookbooks/shared/${bakeId}/recipes/${soupId}/edit`)
    expect(readText(app.root.querySelector('[data-editor-notice]'))).toBe("You are changing a recipe of Casey Cook's household.")
    expect(app.input('Title').value).toBe('Lentil soup')
    expect(app.root.querySelector('[data-recipe-photo], [data-photo-area]')).toBeNull()
    expect(app.root.textContent).not.toContain('Tags')
    expect(app.root.textContent).not.toContain('Photo')
  })

  it('saves to the shared address and goes back to the shared recipe', async () => {
    const app = await openRecipeEditor({ [`PUT ${recipePath}`]: () => Response.json({ ...openSharedRecipe(), version: 2, title: 'Red lentil soup' }) })
    app.type(app.input('Title'), 'Red lentil soup')
    await app.settle()

    await save(app)

    const sent = (await findRequests(app, 'PUT', recipePath)[0]!.json()) as RecipeUpdate
    expect(sent.title).toBe('Red lentil soup')
    expect(sent.version).toBe(1)
    expect(findRequests(app, 'PUT', `${base}/recipes/${soupId}`)).toHaveLength(0)
    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/cookbooks/shared/${bakeId}/recipes/${soupId}`))
  })

  it('goes back to the shared recipe on Cancel', async () => {
    const app = await openRecipeEditor()

    expect(readText(app.root.querySelector('a[href$="/recipes/' + soupId + '"]'))).toBe('Cancel')
  })

  it('says someone else saved first, and loads the latest from the shared address', async () => {
    const latest = { ...openSharedRecipe(), version: 3, title: 'Lentil soup, by Casey' }
    let savedSince = false
    const app = await openRecipeEditor({
      [`GET ${recipePath}`]: () => Response.json(savedSince ? latest : openSharedRecipe()),
      [`PUT ${recipePath}`]: () => makeRefusalResponse(409, 'recipe-changed', 'The recipe was changed after the version this edit started from.'),
    })
    savedSince = true
    app.type(app.input('Title'), 'Mine')
    await save(app)
    expect(app.root.textContent).toContain('Someone else saved this recipe first')
    expect(app.input('Title').value).toBe('Mine')

    app.button('Load the latest version').click()

    await vi.waitFor(() => expect(app.input('Title').value).toBe('Lentil soup, by Casey'))
    expect(findRequests(app, 'GET', `${base}/recipes/${soupId}`)).toHaveLength(0)
  })

  it('keeps what was typed and shows the server\'s sentence on a refusal', async () => {
    const app = await openRecipeEditor({ [`PUT ${recipePath}`]: () => makeRefusalResponse(403, 'cookbook-read-only', readOnly) })
    app.type(app.input('Title'), 'Mine')

    await save(app)

    expect(app.root.textContent).toContain(readOnly)
    expect(app.input('Title').value).toBe('Mine')
    expect(app.where().name).toBe('shared-recipe-edit')
  })

  it('names the field of a fault as the household\'s own editor does', async () => {
    const app = await openRecipeEditor({ [`PUT ${recipePath}`]: () => makeRefusalResponse(400, 'recipe-invalid', "The recipe's title is missing.", { field: 'title' }) })
    app.type(app.input('Title'), 'x')

    await save(app)

    expect(app.root.textContent).toContain("The recipe's title is missing.")
  })
})

describe('a shared recipe whose line uses another recipe', () => {
  it('shows Recipe: and its title as text after the line, with no link', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}/recipes/${soupId}`, { [`GET ${recipePath}`]: () => Response.json(pizzaWithDough) })
    await vi.waitFor(() => expect(app.root.querySelector('[data-ingredient]')).not.toBeNull())

    const shown = app.root.querySelector('[data-ingredient] [data-sub-recipe]')!
    expect(readText(shown)).toBe('Recipe: Pizza dough')
    expect(shown.querySelector('a')).toBeNull()
  })
})
