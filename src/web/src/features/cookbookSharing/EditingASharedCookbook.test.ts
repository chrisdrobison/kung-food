import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail, UpdatedRecipe } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, menuButton, menuEntries, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, pizzaWithDough, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const bakeId = '44444444-0000-4000-8000-000000000001'
const breadId = '55555555-0000-4000-8000-000000000001'
const bookPath = `${base}/shared-cookbooks/${bakeId}`
const recipePath = `${bookPath}/recipes/${soupId}`
const readOnly = 'Your household can read this cookbook, not change it.'

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, (request: Request) => Response | Promise<Response>>

const item = (id: string, title: string) => ({ id, title, createdAt: '2026-12-01T10:00:00Z', tags: [] as string[] })
const refusal = (status: number, slug: string, detail: string, extra: object = {}) =>
  Response.json({ type: `urn:kungfood:problem:${slug}`, title: slug, status, detail, ...extra }, { status, headers: { 'Content-Type': 'application/problem+json' } })

let role: 'Viewer' | 'Commenter' | 'Editor'
let apps: App[]

const shared = (): RecipeDetail => ({ ...soup, tags: undefined })

const answers = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/cookbooks`]: () => Response.json([]),
  [`GET ${base}/shared-cookbooks`]: () => Response.json([]),
  [`GET ${bookPath}`]: () =>
    Response.json({ id: bakeId, name: 'Sunday lunches', householdName: "Casey Cook's household", role, recipes: [item(soupId, 'Lentil soup'), item(breadId, 'Soda bread')], sections: [] }),
  [`GET ${recipePath}`]: () => Response.json(shared()),
  ...extra,
})

async function open(path: string, extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(path, answers(extra), true)
  apps.push(app)
  return app
}

const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const asked = (app: App, method: string, path: string) => app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)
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

    await openMenu(menuButton(app.root, 'More for this cookbook')!)
    expect(menuEntries().map((e) => text(e))).toEqual(['Change order', 'Remove'])
    document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }))
    expect(app.root.querySelectorAll('[data-recipe-menu]')).toHaveLength(2)
  })

  it('does not offer Change order for a cookbook with one recipe', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, {
      [`GET ${bookPath}`]: () => Response.json({ id: bakeId, name: 'Sunday lunches', householdName: "Casey Cook's household", role, recipes: [item(soupId, 'Lentil soup')], sections: [] }),
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())

    await openMenu(menuButton(app.root, 'More for this cookbook')!)

    expect(menuEntries().map((e) => text(e))).toEqual(['Remove'])
  })

  it('asks before removing a recipe, with its words, and sends nothing on Cancel', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())

    await chooseFromMenu(menuButton(app.root, 'More for Lentil soup')!, 'Remove from cookbook')
    await vi.waitFor(() => expect(dialog()).not.toBeNull())

    expect(text(dialog()!.querySelector('h2, [role="heading"]'))).toBe('Remove “Lentil soup”?')
    expect(text(dialog()!.querySelector('[data-take-out-warning]'))).toBe("You cannot add it back. Casey Cook's household keeps the recipe.")
    ;[...dialog()!.querySelectorAll('button')].find((b) => text(b) === 'Cancel')!.click()
    await vi.waitFor(() => expect(dialog()).toBeNull())
    expect(asked(app, 'DELETE', `${recipePath}`)).toHaveLength(0)
    expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2)
  })

  it('removes the recipe once confirmed', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`DELETE ${recipePath}`]: () => new Response(null, { status: 204 }) })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())
    await chooseFromMenu(menuButton(app.root, 'More for Lentil soup')!, 'Remove from cookbook')
    await vi.waitFor(() => expect(dialog()).not.toBeNull())

    dialog()!.querySelector<HTMLButtonElement>('[data-take-out-confirm]')!.click()

    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(1))
    expect(asked(app, 'DELETE', recipePath)).toHaveLength(1)
    expect(text(app.root.querySelector('h1'))).toBe('Sunday lunches 1')
    await vi.waitFor(() => expect(document.activeElement?.getAttribute('aria-label')).toBe('More for Soda bread'))
  })

  it('shows the server\'s sentence and keeps the recipe when the role was taken away', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`DELETE ${recipePath}`]: () => refusal(403, 'cookbook-read-only', readOnly) })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())
    await chooseFromMenu(menuButton(app.root, 'More for Lentil soup')!, 'Remove from cookbook')
    await vi.waitFor(() => expect(dialog()).not.toBeNull())

    dialog()!.querySelector<HTMLButtonElement>('[data-take-out-confirm]')!.click()

    await vi.waitFor(() => expect(text(app.root.querySelector('[data-cookbook-problem]'))).toContain(readOnly))
    expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2)
  })

  it('sends the new order when a recipe is moved in Change order', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`PUT ${bookPath}/order`]: () => new Response(null, { status: 204 }) })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())
    await chooseFromMenu(menuButton(app.root, 'More for this cookbook')!, 'Change order')
    await vi.waitFor(() => expect(app.root.querySelector('[data-order-done]')).not.toBeNull())

    altDown(app.root.querySelectorAll<HTMLElement>('[data-cookbook-recipe] [data-sort-handle]')[0]!)

    await vi.waitFor(() => expect(asked(app, 'PUT', `${bookPath}/order`)).toHaveLength(1))
    expect(await asked(app, 'PUT', `${bookPath}/order`)[0]!.json()).toEqual({ recipeIds: [breadId, soupId], sections: [] })
    expect(text(app.root.querySelector('[data-cookbook-announcement]'))).toBe('Lentil soup moved to position 2 of 2.')
  })

  it('puts the order back and shows the sentence when the role was taken away', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`PUT ${bookPath}/order`]: () => refusal(403, 'cookbook-read-only', readOnly) })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())
    await chooseFromMenu(menuButton(app.root, 'More for this cookbook')!, 'Change order')
    await vi.waitFor(() => expect(app.root.querySelector('[data-order-done]')).not.toBeNull())

    altDown(app.root.querySelectorAll<HTMLElement>('[data-cookbook-recipe] [data-sort-handle]')[0]!)

    await vi.waitFor(() => expect(text(app.root.querySelector('[data-cookbook-problem]'))).toContain(readOnly))
    expect([...app.root.querySelectorAll('[data-cookbook-recipe] [data-recipe-title]')].map((e) => text(e))).toEqual(['Lentil soup', 'Soda bread'])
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
    await openMenu(menuButton(app.root, 'More for this cookbook')!)
    expect(menuEntries().map((e) => text(e))).toEqual(['Remove'])
    document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }))

    const recipe = await open(`/cookbooks/shared/${bakeId}/recipes/${soupId}`)
    await vi.waitFor(() => expect(recipe.root.querySelector('[data-shared-recipe-page]')).not.toBeNull())
    expect(recipe.root.querySelector('[data-shared-recipe-edit]')).toBeNull()
  })

  it('opening the edit address shows the sentence and no editor', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}/recipes/${soupId}/edit`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-read-only]')).not.toBeNull())

    expect(text(app.root.querySelector('[data-shared-read-only]'))).toBe(readOnly)
    expect(app.root.querySelector('[data-recipe-editor]')).toBeNull()
  })
})

describe('the shared recipe editor', () => {
  async function edit(extra: Answers = {}) {
    const app = await open(`/cookbooks/shared/${bakeId}/recipes/${soupId}`, extra)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe-edit]')).not.toBeNull())
    ;(app.root.querySelector('[data-shared-recipe-edit]') as HTMLElement).click()
    await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-editor]')).not.toBeNull())
    return app
  }

  const save = async (app: App) => {
    app.button('Save recipe').click()
    await app.settle()
    await new Promise((resolve) => setTimeout(resolve, 30))
    await app.settle()
  }

  it('opens from Edit at its address, with the one line, and without the photo and tags', async () => {
    const app = await edit()

    expect(app.where().fullPath).toBe(`/cookbooks/shared/${bakeId}/recipes/${soupId}/edit`)
    expect(text(app.root.querySelector('[data-editor-notice]'))).toBe("You are changing a recipe of Casey Cook's household.")
    expect(app.input('Title').value).toBe('Lentil soup')
    expect(app.root.querySelector('[data-recipe-photo], [data-photo-area]')).toBeNull()
    expect(app.root.textContent).not.toContain('Tags')
    expect(app.root.textContent).not.toContain('Photo')
  })

  it('saves to the shared address and goes back to the shared recipe', async () => {
    const app = await edit({ [`PUT ${recipePath}`]: () => Response.json({ ...shared(), version: 2, title: 'Red lentil soup' }) })
    app.type(app.input('Title'), 'Red lentil soup')
    await app.settle()

    await save(app)

    const sent = (await asked(app, 'PUT', recipePath)[0]!.json()) as UpdatedRecipe
    expect(sent.title).toBe('Red lentil soup')
    expect(sent.version).toBe(1)
    expect(asked(app, 'PUT', `${base}/recipes/${soupId}`)).toHaveLength(0)
    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/cookbooks/shared/${bakeId}/recipes/${soupId}`))
  })

  it('goes back to the shared recipe on Cancel', async () => {
    const app = await edit()

    expect(text(app.root.querySelector('a[href$="/recipes/' + soupId + '"]'))).toBe('Cancel')
  })

  it('says someone else saved first, and loads the latest from the shared address', async () => {
    const latest = { ...shared(), version: 3, title: 'Lentil soup, by Casey' }
    let savedSince = false
    const app = await edit({
      [`GET ${recipePath}`]: () => Response.json(savedSince ? latest : shared()),
      [`PUT ${recipePath}`]: () => refusal(409, 'recipe-changed', 'The recipe was changed after the version this edit started from.'),
    })
    savedSince = true
    app.type(app.input('Title'), 'Mine')
    await save(app)
    expect(app.root.textContent).toContain('Someone else saved this recipe first')
    expect(app.input('Title').value).toBe('Mine')

    app.button('Load the latest version').click()

    await vi.waitFor(() => expect(app.input('Title').value).toBe('Lentil soup, by Casey'))
    expect(asked(app, 'GET', `${base}/recipes/${soupId}`)).toHaveLength(0)
  })

  it('keeps what was typed and shows the server\'s sentence on a refusal', async () => {
    const app = await edit({ [`PUT ${recipePath}`]: () => refusal(403, 'cookbook-read-only', readOnly) })
    app.type(app.input('Title'), 'Mine')

    await save(app)

    expect(app.root.textContent).toContain(readOnly)
    expect(app.input('Title').value).toBe('Mine')
    expect(app.where().name).toBe('shared-recipe-edit')
  })

  it('names the field of a fault as the household\'s own editor does', async () => {
    const app = await edit({ [`PUT ${recipePath}`]: () => refusal(400, 'recipe-invalid', "The recipe's title is missing.", { field: 'title' }) })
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
    expect(text(shown)).toBe('Recipe: Pizza dough')
    expect(shown.querySelector('a')).toBeNull()
  })
})
