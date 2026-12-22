import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, readEntryNamed, findMenuButton, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog } from '@/test/queries'

const bakeId = '44444444-0000-4000-8000-000000000001'
const base = `/api/households/${householdId}`
const bookPath = `${base}/cookbooks/${bakeId}`

const makeItem = (id: string, title: string) => ({ id, title, createdAt: '2026-12-01T10:00:00Z', tags: [] as string[] })
const lentils = makeItem(soupId, 'Lentil soup')
const bread = makeItem('55555555-0000-4000-8000-000000000001', 'Soda bread')
const stew = makeItem('55555555-0000-4000-8000-000000000002', 'Bean stew')

let cookbook: { id: string; name: string; description?: string; recipes: ReturnType<typeof makeItem>[]; sections: unknown[] }
let listed: { id: string; name: string; recipeCount: number; description?: string }[]
let holding: { id: string; name: string }[]

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/cookbooks`]: () => Response.json(listed),
  [`GET ${bookPath}`]: () => Response.json(cookbook),
  [`GET ${base}/recipes`]: () => Response.json([lentils, bread, stew]),
  [`GET ${base}/recipes/${soupId}`]: () => Response.json(soup),
  [`GET ${base}/recipes/${soupId}/cookbooks`]: () => Response.json(holding),
  [`PUT ${bookPath}/order`]: () => new Response(null, { status: 204 }),
  [`PUT ${bookPath}/recipes/${stew.id}`]: () => new Response(null, { status: 204 }),
  [`DELETE ${bookPath}/recipes/${bread.id}`]: () => new Response(null, { status: 204 }),
  [`DELETE ${bookPath}/recipes/${soupId}`]: () => new Response(null, { status: 204 }),
  [`DELETE ${bookPath}`]: () => new Response(null, { status: 204 }),
  ...extra,
})

async function open(path: string, extra: Answers = {}, text = '') {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(path, buildAnswerRoutes(extra), true)
  if (text) await vi.waitFor(() => expect(app.root.textContent).toContain(text))
  return app
}

type App = Awaited<ReturnType<typeof open>>
const findInDialog = (label: string) =>
  [...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.includes(label)) as HTMLButtonElement
const rows = (app: App) => [...app.root.querySelectorAll('[data-cookbook-recipe]')].map((r) => r.querySelector('[data-recipe-title]')?.textContent?.trim())
const bookMenu = (app: App) => findMenuButton(app.root, 'More for this cookbook')!
const recipeMenu = (app: App, title: string) => findMenuButton(app.root, `More for ${title}`)!
async function startOrdering(app: App) {
  await chooseFromMenu(bookMenu(app), 'Change order')
  await vi.waitFor(() => expect(app.root.querySelector('[data-order-done]')).not.toBeNull())
}
const handle = (app: App, at: number) => app.root.querySelectorAll<HTMLElement>('[data-cookbook-recipe] [data-sort-handle]')[at]!
const findRequests = (app: App, method: string, path: string) =>
  app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)
const pressAltArrowDown = (el: HTMLElement) =>
  el.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', altKey: true, bubbles: true, cancelable: true }))

beforeEach(async () => {
  cookbook = { id: bakeId, name: 'Weeknights', description: 'Quick and easy', recipes: [lentils, bread], sections: [] }
  listed = [{ id: bakeId, name: 'Weeknights', recipeCount: 2, description: 'Quick and easy' }]
  holding = [{ id: bakeId, name: 'Weeknights' }]
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the cookbooks page', () => {
  it('lists each cookbook as a tile with its name and how many recipes it holds, and no description', async () => {
    const app = await open('/cookbooks', {}, 'Weeknights')

    const row = app.root.querySelector('[data-cookbook-row]')!
    expect(row.textContent).not.toContain('Quick and easy')
    expect(row.querySelector('[data-cookbook-row-count]')!.textContent).toBe('2 recipes')
    expect(app.root.querySelector('[data-cookbooks-count]')!.textContent).toBe('1')
    expect(row.getAttribute('href')).toBe(`/cookbooks/${bakeId}`)
  })

  it('marks Cookbooks in the side bar', async () => {
    const app = await open('/cookbooks', {}, 'Weeknights')

    const current = [...app.root.querySelectorAll('nav a[aria-current="page"]')].map((a) => a.textContent?.trim())
    expect(current).toEqual(['Cookbooks'])
  })

  it('offers to make a cookbook without a sentence about having none', async () => {
    listed = []
    const app = await open('/cookbooks', {}, 'New cookbook')

    expect(app.root.querySelector('[data-cookbooks-empty]')).toBeNull()
    expect(app.root.textContent).not.toContain('You have no cookbooks yet.')
    expect(app.button('New cookbook')).toBeDefined()
  })

  it('says it needs a connection when the server cannot be reached', async () => {
    const app = await open('/cookbooks', { [`GET ${base}/cookbooks`]: () => Promise.reject(new TypeError('x')) as never }, 'Could not load')

    expect(app.root.textContent).toContain('Cookbooks need a connection')
  })

  it('makes a cookbook from a small dialog and opens it', async () => {
    listed = []
    const created = { id: bakeId, name: 'Weeknights', recipeCount: 0 }
    const app = await open('/cookbooks', { [`POST ${base}/cookbooks`]: () => Response.json(created, { status: 201 }) }, 'New cookbook')
    app.button('New cookbook').click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    const field = findDialog()!.querySelector<HTMLInputElement>('input')!
    app.type(field, '  Weeknights ')

    findInDialog('Create cookbook').click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/cookbooks/${bakeId}`))
    const sent = await findRequests(app, 'POST', `${base}/cookbooks`)[0]!.json()
    expect(sent.name).toBe('Weeknights')
  })

  it('shows what the server refused on the name field and keeps the dialog open', async () => {
    const app = await open(
      '/cookbooks',
      { [`POST ${base}/cookbooks`]: () => makeProblemResponse(409, 'cookbook-name-taken', 'A cookbook with that name already exists.') },
      'Weeknights',
    )
    app.button('New cookbook').click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    app.type(findDialog()!.querySelector<HTMLInputElement>('input')!, 'weeknights')

    findInDialog('Create cookbook').click()

    await vi.waitFor(() => expect(findDialog()!.textContent).toContain('A cookbook with that name already exists.'))
    expect(app.where().fullPath).toBe('/cookbooks')
  })

  it('asks for a name before sending anything', async () => {
    const app = await open('/cookbooks', {}, 'Weeknights')
    app.button('New cookbook').click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())

    findInDialog('Create cookbook').click()

    await vi.waitFor(() => expect(findDialog()!.textContent).toContain('Give the cookbook a name.'))
    expect(findRequests(app, 'POST', `${base}/cookbooks`)).toHaveLength(0)
  })
})

describe('a cookbook page', () => {
  it('shows the name, description and recipes in order', async () => {
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')

    expect(app.root.querySelector('h1')!.firstChild!.textContent!.trim()).toBe('Weeknights')
    expect(app.root.querySelector('[data-cookbook-description]')!.textContent).toBe('Quick and easy')
    expect(rows(app)).toEqual(['Lentil soup', 'Soda bread'])
    expect(app.root.querySelector('[data-cookbook-count]')!.textContent).toBe('2')
  })

  it('keeps the Saved status in the DOM as a live region that takes no room while it is empty', async () => {
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')

    const saved = app.root.querySelector<HTMLElement>('[data-cookbook-saved]')!
    expect(saved.getAttribute('role')).toBe('status')
    expect(saved.innerHTML).toBe('')
    expect(saved.className).toContain('empty:sr-only')
    expect(saved.parentElement!.className).toContain('flex-col')
    expect(saved.parentElement!.className).not.toContain('space-y')
  })

  it('moves a recipe with Alt and the arrow, saves the order, says so and keeps the handle focused', async () => {
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')
    await startOrdering(app)
    handle(app, 0).focus()

    pressAltArrowDown(handle(app, 0))

    await vi.waitFor(() => expect(rows(app)).toEqual(['Soda bread', 'Lentil soup']))
    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-announcement]')!.textContent).toBe('Lentil soup moved to position 2 of 2.'))
    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-saved]')!.textContent?.trim()).toBe('Saved'))
    expect(await findRequests(app, 'PUT', `${bookPath}/order`)[0]!.json()).toEqual({ recipeIds: [bread.id, soupId], sections: [] })
    await vi.waitFor(() => expect(document.activeElement).toBe(handle(app, 1)))
  })

  it('says a recipe is already last instead of moving it', async () => {
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')
    await startOrdering(app)

    pressAltArrowDown(handle(app, 1))

    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-announcement]')!.textContent).toBe('Soda bread is already last.'))
    expect(findRequests(app, 'PUT', `${bookPath}/order`)).toHaveLength(0)
  })

  it('puts the order back and says so when the server refuses it', async () => {
    const app = await open(
      `/cookbooks/${bakeId}`,
      { [`PUT ${bookPath}/order`]: () => makeProblemResponse(500, 'server-error', 'Something went wrong.') },
      'Lentil soup',
    )
    await startOrdering(app)

    pressAltArrowDown(handle(app, 0))

    await expectToast('put back as it was')
    expect(rows(app)).toEqual(['Lentil soup', 'Soda bread'])
  })

  it('removes a recipe from the cookbook with its menu and keeps focus on the menu of the next recipe', async () => {
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')

    await chooseFromMenu(recipeMenu(app, 'Lentil soup'), 'Remove from cookbook')

    await vi.waitFor(() => expect(rows(app)).toEqual(['Soda bread']))
    expect(findRequests(app, 'DELETE', `${bookPath}/recipes/${soupId}`)).toHaveLength(1)
    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-announcement]')!.textContent).toBe('Lentil soup removed from Weeknights.'))
    await vi.waitFor(() => expect(document.activeElement).toBe(recipeMenu(app, 'Soda bread')))
  })

  it('keeps a recipe the server would not remove', async () => {
    const app = await open(
      `/cookbooks/${bakeId}`,
      { [`DELETE ${bookPath}/recipes/${bread.id}`]: () => makeProblemResponse(500, 'server-error', 'Something went wrong.') },
      'Lentil soup',
    )

    await chooseFromMenu(recipeMenu(app, 'Soda bread'), 'Remove from cookbook')

    await vi.waitFor(() => expect(readToasts()).toHaveLength(1))
    expect(rows(app)).toEqual(['Lentil soup', 'Soda bread'])
  })

  it('adds recipes from a search dialog, showing the ones already in as added', async () => {
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')
    app.button('Add recipes').click()
    await vi.waitFor(() => expect(findDialog()!.querySelectorAll('[data-add-row]')).toHaveLength(3))

    const added = [...findDialog()!.querySelectorAll('[data-recipe-added]')].map((b) => b.closest('[data-add-row]')!.getAttribute('data-recipe-id'))
    expect(added.sort()).toEqual([soupId, bread.id].sort())

    findDialog()!.querySelector<HTMLButtonElement>('[data-recipe-add]')!.click()

    await vi.waitFor(() => expect(rows(app)).toEqual(['Lentil soup', 'Soda bread', 'Bean stew']))
    expect(findRequests(app, 'PUT', `${bookPath}/recipes/${stew.id}`)).toHaveLength(1)
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-add-status]')!.textContent).toContain('Bean stew added to Weeknights.'))
  })

  it('asks before deleting, says the recipes are kept, then goes back to the list with a message', async () => {
    listed = []
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')
    await chooseFromMenu(bookMenu(app), 'Delete cookbook')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(findDialog()!.textContent).toContain('Its recipes are kept.')
    await vi.waitFor(() => expect(document.activeElement).toBe(findInDialog('Cancel')))

    findInDialog('Delete cookbook').click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe('/cookbooks'))
    expect(findRequests(app, 'DELETE', bookPath)).toHaveLength(1)
    await vi.waitFor(() => expect(readToasts()).toEqual(['“Weeknights” was deleted. Its recipes are kept.']))
  })

  it('edits the name and description in the same dialog', async () => {
    const renamed = { id: bakeId, name: 'Busy nights', recipeCount: 2, description: 'Fast' }
    const app = await open(`/cookbooks/${bakeId}`, { [`PUT ${bookPath}`]: () => Response.json(renamed) }, 'Lentil soup')
    await chooseFromMenu(bookMenu(app), 'Edit name and description')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(findDialog()!.querySelector<HTMLInputElement>('input')!.value).toBe('Weeknights')
    app.type(findDialog()!.querySelector<HTMLInputElement>('input')!, 'Busy nights')

    findInDialog('Save cookbook').click()

    await vi.waitFor(() => expect(app.root.querySelector('h1')!.firstChild!.textContent!.trim()).toBe('Busy nights'))
  })

  it('keeps Edit, New section, Find duplicates, Change order, Share, Print and Delete in the cookbook menu, with Delete last', async () => {
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')

    await openMenu(bookMenu(app))

    expect([...document.body.querySelectorAll('[role="menuitem"]')].map((e) => e.textContent?.trim())).toEqual([
      'Edit name and description',
      'New section',
      'Find duplicates',
      'Change order',
      'Share',
      'Print',
      'Delete cookbook',
    ])
  })

  it('opens the print page of the cookbook in a new tab from the menu', async () => {
    const opened = vi.spyOn(window, 'open').mockReturnValue(null)
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')

    await chooseFromMenu(bookMenu(app), 'Print')

    expect(opened).toHaveBeenCalledWith(`/api/households/${householdId}/cookbooks/${bakeId}/print`, '_blank')
    opened.mockRestore()
  })

  it('does not offer Print for a cookbook with no recipes', async () => {
    cookbook = { ...cookbook, recipes: [] }
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Weeknights')

    await openMenu(bookMenu(app))

    expect(readEntryNamed('Print')).toBeUndefined()
  })

  it('does not offer Change order for a cookbook with fewer than two recipes', async () => {
    cookbook = { ...cookbook, recipes: [lentils] }
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')

    await openMenu(bookMenu(app))

    expect(readEntryNamed('Change order')).toBeUndefined()
  })

  it('replaces the grid by a list with a handle for each recipe and a Done button, and gives focus back to the menu on Done', async () => {
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')

    await startOrdering(app)

    expect(app.root.querySelector('h1')!.textContent).toContain('Order of Weeknights')
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('h1')))
    expect(app.root.querySelectorAll('[data-cookbook-recipe] [data-sort-handle]')).toHaveLength(2)
    expect(app.root.querySelector('[data-recipe-menu]')).toBeNull()
    app.root.querySelector<HTMLButtonElement>('[data-order-done]')!.click()
    await vi.waitFor(() => expect(app.root.querySelector('[data-order-done]')).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(bookMenu(app)))
    expect(app.root.querySelectorAll('[data-recipe-menu]')).toHaveLength(2)
  })

  it('moves focus to the Add recipes button when the last recipe is removed, and says nothing about an empty cookbook', async () => {
    cookbook = { ...cookbook, recipes: [lentils] }
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')

    await chooseFromMenu(recipeMenu(app, 'Lentil soup'), 'Remove from cookbook')

    await vi.waitFor(() => expect(rows(app)).toEqual([]))
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('[data-add-recipes-open]')))
    expect(app.root.textContent).not.toContain('no recipes')
  })

  it('gives focus back to the cookbook menu when the delete question is cancelled', async () => {
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')
    await chooseFromMenu(bookMenu(app), 'Delete cookbook')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(findInDialog('Cancel')))

    findInDialog('Cancel').click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(bookMenu(app)))
  })

  it('says it needs a connection when it cannot be read', async () => {
    const app = await open(`/cookbooks/${bakeId}`, { [`GET ${bookPath}`]: () => Promise.reject(new TypeError('x')) as never }, 'Could not load')

    expect(app.root.textContent).toContain('Cookbooks need a connection')
  })
})

async function openCookbooksDialog(app: App) {
  await vi.waitFor(() => expect(findRequests(app, 'GET', `${base}/cookbooks`).length).toBeGreaterThan(0))
  await app.settle()
  await chooseFromMenu(findMenuButton(app.root, 'More for this recipe')!, 'Cookbooks')
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
}

describe('the recipe page', () => {
  it('names the cookbooks the recipe is in, each a link', async () => {
    const app = await open(`/recipes/${soupId}`, {}, 'Lentil soup')
    await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-cookbook-link]')).not.toBeNull())

    const links = [...app.root.querySelectorAll<HTMLAnchorElement>('[data-recipe-cookbook-link]')]
    expect(links.map((a) => a.textContent)).toEqual(['Weeknights'])
    expect(links[0]!.getAttribute('href')).toBe(`/cookbooks/${bakeId}`)
  })

  it('ticks and unticks cookbooks at once and says what happened', async () => {
    holding = []
    listed = [
      { id: bakeId, name: 'Weeknights', recipeCount: 2 },
      { id: '66666666-0000-4000-8000-000000000001', name: 'Sundays', recipeCount: 0 },
    ]
    const app = await open(
      `/recipes/${soupId}`,
      { [`PUT ${bookPath}/recipes/${soupId}`]: () => new Response(null, { status: 204 }), [`DELETE ${bookPath}/recipes/${soupId}`]: () => new Response(null, { status: 204 }) },
      'Lentil soup',
    )
    await openCookbooksDialog(app)
    const findTicks = () => [...findDialog()!.querySelectorAll<HTMLButtonElement>('li button[role="checkbox"]')]
    expect(findTicks()).toHaveLength(2)
    const weeknights = findTicks().find((t) => t.closest('li')!.textContent!.includes('Weeknights'))!

    weeknights.click()

    await vi.waitFor(() => expect(findRequests(app, 'PUT', `${bookPath}/recipes/${soupId}`)).toHaveLength(1))
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-recipe-cookbooks-status]')!.textContent).toBe('Lentil soup added to Weeknights.'))
    await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-cookbook-link]')!.textContent).toBe('Weeknights'))

    findTicks().find((t) => t.closest('li')!.textContent!.includes('Weeknights'))!.click()

    await vi.waitFor(() => expect(findRequests(app, 'DELETE', `${bookPath}/recipes/${soupId}`)).toHaveLength(1))
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-recipe-cookbooks-status]')!.textContent).toBe('Lentil soup removed from Weeknights.'))
  })

  it('makes a new cookbook inline and puts the recipe in it', async () => {
    holding = []
    const made = { id: bakeId, name: 'Sundays', recipeCount: 0 }
    const app = await open(
      `/recipes/${soupId}`,
      {
        [`POST ${base}/cookbooks`]: () => Response.json(made, { status: 201 }),
        [`PUT ${bookPath}/recipes/${soupId}`]: () => new Response(null, { status: 204 }),
      },
      'Lentil soup',
    )
    await openCookbooksDialog(app)
    app.type(findDialog()!.querySelector<HTMLInputElement>('input[name="new-cookbook-name"]')!, 'Sundays')

    findDialog()!.querySelector<HTMLButtonElement>('[data-cookbook-create]')!.click()

    await vi.waitFor(() => expect(findRequests(app, 'PUT', `${bookPath}/recipes/${soupId}`)).toHaveLength(1))
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-recipe-cookbooks-status]')!.textContent).toBe('Lentil soup added to Sundays.'))
  })

  it('hides the control while the recipe shows from the copy on the device', async () => {
    const online = await open(`/recipes/${soupId}`, {}, 'Lentil soup')
    online.unmount()

    const app = await open(
      `/recipes/${soupId}`,
      { [`GET ${base}/recipes/${soupId}`]: () => Promise.reject(new TypeError('x')) as never },
      'Showing the copy saved on this device',
    )

    expect(app.root.querySelector('[data-recipe-cookbooks]')).toBeNull()
    expect(findRequests(app, 'GET', `${base}/recipes/${soupId}/cookbooks`)).toHaveLength(0)
  })
})
