import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, findEntryNamed, findMenuButton, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { expectToast, pressUndo, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog } from '@/test/queries'
import { makeCookbookItem, makeListedCookbook } from '@/test/cookbookFakes'

const bakeId = '44444444-0000-4000-8000-000000000001'
const base = `/api/households/${householdId}`
const bookPath = `${base}/cookbooks/${bakeId}`

const lentils = makeCookbookItem(soupId, 'Lentil soup')
const bread = makeCookbookItem('55555555-0000-4000-8000-000000000001', 'Soda bread')
const stew = makeCookbookItem('55555555-0000-4000-8000-000000000002', 'Bean stew')

let cookbook: { id: string; name: string; description?: string; recipes: ReturnType<typeof makeCookbookItem>[]; sections: unknown[] }
let listed: ReturnType<typeof makeListedCookbook>[]
let holding: { id: string; name: string }[]

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
function dropRecipe(id: string) {
  cookbook = { ...cookbook, recipes: cookbook.recipes.filter((recipe) => recipe.id !== id) }
  return new Response(null, { status: 204 })
}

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
  [`DELETE ${bookPath}/recipes/${bread.id}`]: () => dropRecipe(bread.id),
  [`DELETE ${bookPath}/recipes/${soupId}`]: () => dropRecipe(soupId),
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
const recipeMenu = (app: App, title: string) => findMenuButton(app.root, `Move or remove ${title}`)!
const findPanelButton = (label: string) => [...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === label) as HTMLButtonElement
async function takeOutFromPanel(app: App, title: string) {
  recipeMenu(app, title).click()
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
  findPanelButton('Take it out of Weeknights').click()
}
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
  listed = [makeListedCookbook(bakeId, 'Weeknights', { description: 'Quick and easy' })]
  holding = [{ id: bakeId, name: 'Weeknights' }]
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the cookbooks page', () => {
  it('draws each cookbook as a book: one link named by the cookbook, its count and who has it', async () => {
    listed = [makeListedCookbook(bakeId, 'Weeknights', { recipeCount: 5, colour: 'Rust', sharedWith: ['Rivera', 'Lee'], description: 'Quick and easy' })]
    const app = await open('/cookbooks', {}, 'Weeknights')

    const link = app.root.querySelector('[data-cookbook-row]')!
    expect(link.getAttribute('href')).toBe(`/cookbooks/${bakeId}`)
    const seen = link.cloneNode(true) as HTMLElement
    seen.querySelectorAll('[aria-hidden="true"]').forEach((hidden) => hidden.remove())
    expect([...seen.children].map((part) => part.textContent!.trim())).toEqual(['Weeknights', '5 recipes', 'Shared with Rivera and Lee'])
    expect(link.querySelector('[data-cookbook-cover]')!.getAttribute('data-colour')).toBe('Rust')
    expect(link.textContent).not.toContain('Quick and easy')
  })

  it.each([
    [['Rivera'], 'Shared with Rivera'],
    [['Rivera', 'Lee', 'Okafor'], 'Shared with Rivera and 2 others'],
  ])('says who has a cookbook shared with %j', async (sharedWith, words) => {
    listed = [makeListedCookbook(bakeId, 'Weeknights', { sharedWith })]
    const app = await open('/cookbooks', {}, 'Weeknights')

    expect(app.root.querySelector('[data-cookbook-row-who]')!.textContent).toBe(words)
  })

  it('shows the photo of the recipe the cover comes from, and a drawn cover without one', async () => {
    const photo = { state: 'Ready', width: 800, height: 600, version: 'v1', placeholder: null, failureReason: null, variants: [{ edge: 400, width: 400 }] }
    listed = [
      makeListedCookbook(bakeId, 'Weeknights', { cover: { recipeId: soupId, title: 'Lentil soup', chosen: false, photo } }),
      makeListedCookbook('44444444-0000-4000-8000-000000000002', 'Empty', { recipeCount: 0 }),
    ]
    const app = await open('/cookbooks', {}, 'Weeknights')

    const [first, second] = app.root.querySelectorAll('[data-cookbook-row]')
    await vi.waitFor(() => expect(first!.querySelector('img')?.getAttribute('src')).toBe(`${base}/recipes/${soupId}/photo/400.webp?v=v1`))
    expect(second!.querySelector('[data-recipe-cover]')).not.toBeNull()
  })

  it('marks Cookbooks in the side bar', async () => {
    const app = await open('/cookbooks', {}, 'Weeknights')

    const current = [...app.root.querySelectorAll('nav a[aria-current="page"]')].map((a) => a.textContent?.trim())
    expect(current).toEqual(['Cookbooks'])
  })

  it('says there are no cookbooks yet and offers to make one', async () => {
    listed = []
    const app = await open('/cookbooks', {}, 'New cookbook')

    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbooks-empty]')?.textContent).toBe('No cookbooks yet.'))
    expect(app.button('New cookbook')).toBeDefined()
  })

  it('says it needs a connection when the server cannot be reached', async () => {
    const app = await open('/cookbooks', { [`GET ${base}/cookbooks`]: () => Promise.reject(new TypeError('x')) as never }, 'Could not load')

    expect(app.root.textContent).toContain('Cookbooks need a connection')
  })

  it('makes a cookbook from a panel with no colours and opens it', async () => {
    listed = []
    const created = makeListedCookbook(bakeId, 'Weeknights', { recipeCount: 0 })
    const app = await open('/cookbooks', { [`POST ${base}/cookbooks`]: () => Response.json(created, { status: 201 }) }, 'New cookbook')
    app.button('New cookbook').click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    const field = findDialog()!.querySelector<HTMLInputElement>('input')!
    app.type(field, '  Weeknights ')
    expect(findDialog()!.querySelector('[data-cookbook-colours]')).toBeNull()

    findPanelButton('Save').click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/cookbooks/${bakeId}`))
    const sent = await findRequests(app, 'POST', `${base}/cookbooks`)[0]!.json()
    expect(sent.name).toBe('Weeknights')
  })

  it('shows what the server refused on the name field and keeps the panel open', async () => {
    const app = await open(
      '/cookbooks',
      { [`POST ${base}/cookbooks`]: () => makeProblemResponse(409, 'cookbook-name-taken', 'A cookbook with that name already exists.') },
      'Weeknights',
    )
    app.button('New cookbook').click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    app.type(findDialog()!.querySelector<HTMLInputElement>('input')!, 'weeknights')

    findPanelButton('Save').click()

    await vi.waitFor(() => expect(findDialog()!.textContent).toContain('A cookbook with that name already exists.'))
    expect(app.where().fullPath).toBe('/cookbooks')
  })

  it('asks for a name before sending anything', async () => {
    const app = await open('/cookbooks', {}, 'Weeknights')
    app.button('New cookbook').click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())

    findPanelButton('Save').click()

    await vi.waitFor(() => expect(findDialog()!.textContent).toContain('Give the cookbook a name.'))
    expect(findRequests(app, 'POST', `${base}/cookbooks`)).toHaveLength(0)
  })
})

describe('a cookbook page', () => {
  it('shows the name, description and recipes in order', async () => {
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')

    expect(app.root.querySelector('h1')!.textContent!.trim()).toBe('Weeknights')
    expect(app.root.querySelector('[data-cookbook-description]')!.textContent).toBe('Quick and easy')
    expect(rows(app)).toEqual(['Lentil soup', 'Soda bread'])
    expect(app.root.querySelector('[data-cookbook-count]')!.textContent).toBe('2 recipes')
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

  it('takes a recipe out from its panel, offers Undo and keeps focus on the button of the next recipe', async () => {
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')

    await takeOutFromPanel(app, 'Lentil soup')

    await vi.waitFor(() => expect(rows(app)).toEqual(['Soda bread']))
    expect(findRequests(app, 'DELETE', `${bookPath}/recipes/${soupId}`)).toHaveLength(1)
    await expectToast('Lentil soup is out of Weeknights.')
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(recipeMenu(app, 'Soda bread')))
  })

  it('puts a recipe taken out back in its place on Undo', async () => {
    const app = await open(`/cookbooks/${bakeId}`, { [`PUT ${bookPath}/recipes/${soupId}`]: () => new Response(null, { status: 204 }) }, 'Lentil soup')
    await takeOutFromPanel(app, 'Lentil soup')

    await pressUndo()

    await vi.waitFor(() => expect(rows(app)).toEqual(['Lentil soup', 'Soda bread']))
    expect(findRequests(app, 'PUT', `${bookPath}/recipes/${soupId}`)).toHaveLength(1)
    await vi.waitFor(() => expect(findRequests(app, 'PUT', `${bookPath}/order`)).toHaveLength(1))
    expect(await findRequests(app, 'PUT', `${bookPath}/order`)[0]!.json()).toEqual({ recipeIds: [soupId, bread.id], sections: [] })
  })

  it('still puts it back when the page has been left before Undo', async () => {
    const app = await open(`/cookbooks/${bakeId}`, { [`PUT ${bookPath}/recipes/${soupId}`]: () => new Response(null, { status: 204 }) }, 'Lentil soup')
    await takeOutFromPanel(app, 'Lentil soup')
    await expectToast('Lentil soup is out of Weeknights.')
    app.root.querySelector<HTMLAnchorElement>('[data-cookbook-header] a[href="/cookbooks"]')!.click()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/cookbooks'))

    await pressUndo()

    await vi.waitFor(() => expect(findRequests(app, 'PUT', `${bookPath}/order`)).toHaveLength(1))
    await expectToast('Undone.')
  })

  it('says so when the recipe cannot be put back', async () => {
    const app = await open(
      `/cookbooks/${bakeId}`,
      { [`PUT ${bookPath}/recipes/${soupId}`]: () => makeProblemResponse(500, 'server-error', 'Something went wrong.') },
      'Lentil soup',
    )
    await takeOutFromPanel(app, 'Lentil soup')

    await pressUndo()

    await expectToast('Lentil soup could not be put back.')
    expect(rows(app)).toEqual(['Soda bread'])
  })

  it('keeps a recipe the server would not remove', async () => {
    const app = await open(
      `/cookbooks/${bakeId}`,
      { [`DELETE ${bookPath}/recipes/${bread.id}`]: () => makeProblemResponse(500, 'server-error', 'Something went wrong.') },
      'Lentil soup',
    )

    await takeOutFromPanel(app, 'Soda bread')

    await expectToast('put back as it was')
    expect(rows(app)).toEqual(['Lentil soup', 'Soda bread'])
  })

  it('adds and takes out with one press each, without moving the rows', async () => {
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')
    app.button('Add recipes').click()
    await vi.waitFor(() => expect(findDialog()!.querySelectorAll('[data-add-row]')).toHaveLength(3))
    const findRowButtons = () => [...findDialog()!.querySelectorAll('[data-add-row] button')].map((b) => b.getAttribute('aria-label'))
    expect(findRowButtons()).toEqual(['Take out Lentil soup', 'Take out Soda bread', 'Add Bean stew'])

    const add = findDialog()!.querySelector<HTMLButtonElement>('button[aria-label="Add Bean stew"]')!
    add.click()
    add.click()

    await vi.waitFor(() => expect(rows(app)).toEqual(['Lentil soup', 'Soda bread', 'Bean stew']))
    await app.settle()
    expect(findRequests(app, 'PUT', `${bookPath}/recipes/${stew.id}`)).toHaveLength(1)
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-add-status]')!.textContent).toContain('Bean stew added to Weeknights.'))
    expect(findRowButtons()).toEqual(['Take out Lentil soup', 'Take out Soda bread', 'Take out Bean stew'])

    findDialog()!.querySelector<HTMLButtonElement>('button[aria-label="Take out Soda bread"]')!.click()

    await vi.waitFor(() => expect(rows(app)).toEqual(['Lentil soup', 'Bean stew']))
    await expectToast('Soda bread is out of Weeknights.')
    expect(findRowButtons()).toEqual(['Take out Lentil soup', 'Add Soda bread', 'Take out Bean stew'])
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

  it('edits the name and description and leaves the colour alone', async () => {
    const renamed = makeListedCookbook(bakeId, 'Busy nights', { description: 'Fast' })
    const app = await open(`/cookbooks/${bakeId}`, { [`PUT ${bookPath}`]: () => Response.json(renamed) }, 'Lentil soup')
    await chooseFromMenu(bookMenu(app), 'Edit cookbook')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(findDialog()!.querySelector<HTMLInputElement>('input')!.value).toBe('Weeknights')
    app.type(findDialog()!.querySelector<HTMLInputElement>('input')!, 'Busy nights')

    findPanelButton('Save').click()

    await vi.waitFor(() => expect(app.root.querySelector('h1')!.textContent!.trim()).toBe('Busy nights'))
    expect(await findRequests(app, 'PUT', bookPath)[0]!.json()).toEqual({ name: 'Busy nights', description: 'Quick and easy' })
  })

  it('offers the six colours, named in words, and sends the one chosen', async () => {
    const app = await open(`/cookbooks/${bakeId}`, { [`PUT ${bookPath}`]: () => Response.json(makeListedCookbook(bakeId, 'Weeknights', { colour: 'Plum' })) }, 'Lentil soup')
    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-cover]')!.getAttribute('data-colour')).toBe('Green'))
    await chooseFromMenu(bookMenu(app), 'Edit cookbook')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    const radios = [...findDialog()!.querySelectorAll<HTMLInputElement>('[data-cookbook-colours] input[type="radio"]')]
    expect(radios.map((r) => r.closest('label')!.textContent!.trim())).toEqual(['Green', 'Rust', 'Saffron', 'Blue', 'Cream', 'Plum'])
    expect(radios.map((r) => r.checked)).toEqual([true, false, false, false, false, false])
    radios[5]!.click()
    listed = [makeListedCookbook(bakeId, 'Weeknights', { colour: 'Plum' })]

    findPanelButton('Save').click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-cover]')!.getAttribute('data-colour')).toBe('Plum'))
    expect((await findRequests(app, 'PUT', bookPath)[0]!.json()).colour).toBe('Plum')
  })

  it('takes its cover, colour and who has it from the list of cookbooks', async () => {
    listed = [makeListedCookbook(bakeId, 'Weeknights', { colour: 'Blue', sharedWith: ['Rivera'] })]
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')

    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-shared]')?.textContent?.trim()).toBe('· Shared with Rivera'))
    expect(app.root.querySelector('[data-cookbook-cover]')!.getAttribute('data-colour')).toBe('Blue')
  })

  it('keeps the colour, cover and who has it when the list of cookbooks cannot be read again', async () => {
    listed = [makeListedCookbook(bakeId, 'Weeknights', { colour: 'Blue', sharedWith: ['Rivera'] })]
    let reads = 0
    const app = await open(
      `/cookbooks/${bakeId}`,
      {
        [`GET ${base}/cookbooks`]: () => (++reads === 1 ? Response.json(listed) : makeProblemResponse(500, 'server-error', 'Something went wrong.')),
        [`GET ${base}/recipes/tags`]: () => Response.json([]),
      },
      'Lentil soup',
    )
    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-shared]')).not.toBeNull())

    await takeOutFromPanel(app, 'Soda bread')
    await vi.waitFor(() => expect(reads).toBeGreaterThan(1))
    await new Promise((resolve) => setTimeout(resolve, 100))
    await app.settle()

    expect(app.root.querySelector('[data-cookbook-cover]')!.getAttribute('data-colour')).toBe('Blue')
    expect(app.root.querySelector('[data-cookbook-shared]')?.textContent?.trim()).toBe('· Shared with Rivera')
  })

  async function openAddPanelHolding(path: string) {
    let answer: () => void = () => {}
    const gate = new Promise<void>((resolve) => (answer = resolve))
    const app = await open(
      `/cookbooks/${bakeId}`,
      {
        [path]: async () => {
          await gate
          return new Response(null, { status: 204 })
        },
      },
      'Lentil soup',
    )
    app.button('Add recipes').click()
    await vi.waitFor(() => expect(findDialog()!.querySelectorAll('[data-add-row]')).toHaveLength(3))
    return { app, answer }
  }
  const findAddButton = (label: string) => findDialog()!.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)!

  it.each([
    ['Add Bean stew', 'Take out Bean stew', `PUT ${bookPath}/recipes/${stew.id}`],
    ['Take out Soda bread', 'Add Soda bread', `DELETE ${bookPath}/recipes/${bread.id}`],
  ])('keeps focus on the button after %s from the keyboard', async (before, after, path) => {
    const { app, answer } = await openAddPanelHolding(path)
    const button = findAddButton(before)
    button.focus()
    button.click()
    // A browser drops focus from a button that is switched off while its request runs.
    button.blur()

    answer()

    await vi.waitFor(() => expect(findAddButton(after)).not.toBeNull())
    await app.settle()
    await vi.waitFor(() => expect(document.activeElement).toBe(findAddButton(after)))
  })

  it('does not take focus back to an add button the member has left', async () => {
    const { app, answer } = await openAddPanelHolding(`PUT ${bookPath}/recipes/${stew.id}`)
    const button = findAddButton('Add Bean stew')
    button.focus()
    button.click()
    const elsewhere = findDialog()!.querySelector<HTMLInputElement>('[data-add-recipes] input')!
    elsewhere.focus()

    answer()

    await vi.waitFor(() => expect(findAddButton('Take out Bean stew')).not.toBeNull())
    await app.settle()
    expect(document.activeElement).toBe(elsewhere)
  })

  it('says when each recipe was last cooked, or never, with the verdicts', async () => {
    cookbook = {
      ...cookbook,
      recipes: [
        { ...lentils, lastCookedOn: '2026-01-05', verdicts: [{ eaterId: 'e1', eaterName: 'Sam', verdict: 'Loved', cookedOn: '2026-01-05' }] } as never,
        bread,
      ],
    }
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')

    const [first, second] = app.root.querySelectorAll('[data-cookbook-recipe]')
    expect(first!.querySelector('[data-recipe-line]')!.textContent).toContain('Cooked')
    expect(first!.querySelectorAll('[data-verdict="Loved"]')).toHaveLength(1)
    expect(second!.querySelector('[data-recipe-line]')!.textContent).toBe('Never cooked')
  })

  it('keeps Edit, Find duplicates, Change order, Print and Delete in the cookbook menu, with Delete last, and Share as a button', async () => {
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')

    await openMenu(bookMenu(app))

    expect([...document.body.querySelectorAll('[role="menuitem"]')].map((e) => e.textContent?.trim())).toEqual([
      'Edit cookbook',
      'Find duplicates',
      'Change order',
      'Print',
      'Delete cookbook',
    ])
    expect(app.button('Share')).toBeDefined()
  })

  it('has Share in the menu on a narrow screen', async () => {
    stubViewport(375)
    stubContainerWidth(343)
    const app = await mountRoutedApp(`/cookbooks/${bakeId}`, buildAnswerRoutes(), true)
    await vi.waitFor(() => expect(app.root.textContent).toContain('Lentil soup'))

    await openMenu(bookMenu(app))

    expect(findEntryNamed('Share')).toBeDefined()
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

    expect(findEntryNamed('Print')).toBeUndefined()
  })

  it('does not offer Change order for a cookbook with fewer than two recipes', async () => {
    cookbook = { ...cookbook, recipes: [lentils] }
    const app = await open(`/cookbooks/${bakeId}`, {}, 'Lentil soup')

    await openMenu(bookMenu(app))

    expect(findEntryNamed('Change order')).toBeUndefined()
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

    await takeOutFromPanel(app, 'Lentil soup')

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
      makeListedCookbook(bakeId, 'Weeknights'),
      makeListedCookbook('66666666-0000-4000-8000-000000000001', 'Sundays', { recipeCount: 0 }),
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
