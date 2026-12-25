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
import { findRequests, readText } from '@/test/queries'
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
    Response.json({ id: bakeId, name: 'Sunday lunches', householdName: "Casey Cook's household", role, colour: 'Green', recipes: [makeCookbookItem(soupId, 'Lentil soup'), makeCookbookItem(breadId, 'Soda bread')], sections: [] }),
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

const findPanel = () => document.body.querySelector<HTMLElement>('[data-recipe-panel]')
const findQuestion = () => document.body.querySelector<HTMLElement>('[data-take-out-warning]')?.closest<HTMLElement>('[role="dialog"]') ?? null

async function openPanel(app: App, title: string) {
  app.root.querySelector<HTMLButtonElement>(`[aria-label="More for ${title}"]`)!.click()
  await vi.waitFor(() => expect(findPanel()).not.toBeNull())
  return findPanel()!
}

async function askToTakeOut(app: App, title: string) {
  ;(await openPanel(app, title)).querySelector<HTMLButtonElement>('[data-recipe-remove]')!.click()
  await vi.waitFor(() => expect(findQuestion()).not.toBeNull())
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
  it('has Change order and Remove in its menu, a … on each card, and says it can be changed', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2))

    expect(readText(app.root.querySelector('[data-shared-line]'))).toBe("From Casey Cook's household · 2 recipes · You can change it")
    await openMenu(findMenuButton(app.root, 'More for this cookbook')!)
    expect(findMenuEntries().map((e) => readText(e))).toEqual(['Change order', 'Remove'])
    document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }))
    expect(app.root.querySelectorAll('[data-recipe-menu]')).toHaveLength(2)
    expect(app.root.querySelector('[aria-label="Save Lentil soup to your recipes"]')).toBeNull()
  })

  it('opens a panel on a card with the recipe’s rows, and no cover', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2))

    const panel = await openPanel(app, 'Lentil soup')

    expect(panel.querySelector('[data-shared-recipe-edit]')!.getAttribute('href')).toBe(`/cookbooks/shared/${bakeId}/recipes/${soupId}/edit`)
    expect(readText(panel.querySelector('[data-shared-recipe-copy]'))).toBe('Save to your recipes')
    expect(readText(panel.querySelector('[data-recipe-remove]'))).toBe('Take it out of the cookbook')
    expect(panel.querySelector('[data-recipe-cover-use]')).toBeNull()
    expect(panel.querySelector<HTMLButtonElement>('[data-recipe-earlier]')!.disabled).toBe(true)
  })

  it('saves from the panel and then offers the copy there', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`POST ${recipePath}/copy`]: () => Response.json({ ...soup, id: 'copy' }, { status: 201 }) })
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2))
    const panel = await openPanel(app, 'Lentil soup')

    panel.querySelector<HTMLButtonElement>('[data-shared-recipe-copy]')!.click()

    await vi.waitFor(() => expect(readText(panel.querySelector('[data-shared-recipe-copied]'))).toBe('Open your copy'))
    expect(panel.querySelector('[data-shared-recipe-copied]')!.getAttribute('href')).toBe('/recipes/copy')
    expect(findRequests(app, 'POST', `${recipePath}/copy`)).toHaveLength(1)
  })

  it('moves a recipe later from the panel', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`PUT ${bookPath}/order`]: () => new Response(null, { status: 204 }) })
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2))
    const panel = await openPanel(app, 'Lentil soup')

    panel.querySelector<HTMLButtonElement>('[data-recipe-later]')!.click()

    await vi.waitFor(() => expect(findRequests(app, 'PUT', `${bookPath}/order`)).toHaveLength(1))
    expect(await findRequests(app, 'PUT', `${bookPath}/order`)[0]!.json()).toEqual({ recipeIds: [breadId, soupId], sections: [] })
  })

  it('does not offer Change order for a cookbook with one recipe', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, {
      [`GET ${bookPath}`]: () => Response.json({ id: bakeId, name: 'Sunday lunches', householdName: "Casey Cook's household", role, recipes: [makeCookbookItem(soupId, 'Lentil soup')], sections: [] }),
    })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())

    await openMenu(findMenuButton(app.root, 'More for this cookbook')!)

    expect(findMenuEntries().map((e) => readText(e))).toEqual(['Remove'])
  })

  it('asks before taking a recipe out, with its words, and sends nothing on Cancel', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())

    await askToTakeOut(app, 'Lentil soup')

    expect(findPanel()).toBeNull()
    expect(readText(findQuestion()!.querySelector('h2, [role="heading"]'))).toBe('Take “Lentil soup” out?')
    expect(readText(findQuestion()!.querySelector('[data-take-out-warning]'))).toBe("It leaves the cookbook for Casey Cook's household too. They keep the recipe, and you cannot add it back.")
    expect(readText(findQuestion()!.querySelector('[data-take-out-confirm]'))).toBe('Take it out')
    ;[...findQuestion()!.querySelectorAll('button')].find((b) => readText(b) === 'Cancel')!.click()
    await vi.waitFor(() => expect(findQuestion()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement?.getAttribute('aria-label')).toBe('More for Lentil soup'))
    expect(findRequests(app, 'DELETE', `${recipePath}`)).toHaveLength(0)
    expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2)
  })

  it('takes the recipe out once confirmed and puts focus on the next card', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`DELETE ${recipePath}`]: () => new Response(null, { status: 204 }) })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())
    await askToTakeOut(app, 'Lentil soup')

    findQuestion()!.querySelector<HTMLButtonElement>('[data-take-out-confirm]')!.click()

    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(1))
    expect(findRequests(app, 'DELETE', recipePath)).toHaveLength(1)
    expect(readText(app.root.querySelector('[data-cookbook-count]'))).toBe('1 recipe')
    await vi.waitFor(() => expect(document.activeElement?.getAttribute('aria-label')).toBe('More for Soda bread'))
  })

  it('shows the server\'s sentence and keeps the recipe when the role was taken away', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`DELETE ${recipePath}`]: () => makeRefusalResponse(403, 'cookbook-read-only', readOnly) })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())
    await askToTakeOut(app, 'Lentil soup')

    findQuestion()!.querySelector<HTMLButtonElement>('[data-take-out-confirm]')!.click()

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
    expect(findMenuButton(recipe.root, 'More for this recipe')).toBeNull()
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
    await vi.waitFor(() => expect(findMenuButton(app.root, 'More for this recipe')).not.toBeNull())
    await chooseFromMenu(findMenuButton(app.root, 'More for this recipe')!, 'Edit the recipe')
    await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-editor]')).not.toBeNull())
    return app
  }

  const save = (app: App) => pressAndWait(app.button('Save recipe'))

  it('opens from Edit the recipe at its address, with the one line, and without the photo and tags', async () => {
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

describe('what an editor’s changes leave on the page', () => {
  const photo = { state: 'Ready', width: 1200, height: 800, placeholder: null, version: 'p1', failureReason: null, variants: [{ edge: 600, width: 600, height: 400 }] }
  const pieId = '55555555-0000-4000-8000-000000000002'
  let listed: object[]
  let cover: string

  beforeEach(() => {
    listed = [makeCookbookItem(soupId, 'Lentil soup'), makeCookbookItem(breadId, 'Soda bread')]
    cover = soupId
  })

  const answerBook = () =>
    Response.json({ id: bakeId, name: 'Sunday lunches', householdName: 'Casey', role, colour: 'Green', cover: { recipeId: cover, title: 'x', chosen: false, photo }, recipes: listed, sections: [] })

  async function openBook(extra: Answers) {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`GET ${bookPath}`]: answerBook, ...extra })
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2))
    return app
  }

  const readCoverAddress = (app: App) => app.root.querySelector('[data-cookbook-header] [data-cookbook-cover] img')?.getAttribute('src')

  it('draws the new cover after the cover recipe is taken out', async () => {
    const app = await openBook({
      [`DELETE ${recipePath}`]: () => {
        cover = breadId
        return new Response(null, { status: 204 })
      },
    })
    await askToTakeOut(app, 'Lentil soup')

    findQuestion()!.querySelector<HTMLButtonElement>('[data-take-out-confirm]')!.click()

    await vi.waitFor(() => expect(readCoverAddress(app)).toContain(breadId))
  })

  it('draws the new cover after the order changes', async () => {
    const app = await openBook({
      [`PUT ${bookPath}/order`]: () => {
        cover = breadId
        return new Response(null, { status: 204 })
      },
    })
    const panel = await openPanel(app, 'Lentil soup')

    panel.querySelector<HTMLButtonElement>('[data-recipe-later]')!.click()

    await vi.waitFor(() => expect(readCoverAddress(app)).toContain(breadId))
  })

  it.each([
    ['takes an older answer when the newer read fails', 'fails', breadId],
    ['keeps a newer answer when an older one arrives after it', 'answers', pieId],
  ])('%s', async (_, later, expected) => {
    let reads = 0
    let finish: () => void = () => {}
    const app = await openBook({
      [`GET ${bookPath}`]: () => {
        reads += 1
        if (reads === 2) {
          cover = breadId
          const older = answerBook()
          return new Promise<Response>((resolve) => (finish = () => resolve(older)))
        }
        if (reads === 3) {
          if (later === 'fails') throw new TypeError('Failed to fetch')
          cover = pieId
        }
        return answerBook()
      },
      [`PUT ${bookPath}/order`]: () => new Response(null, { status: 204 }),
    })
    const panel = await openPanel(app, 'Lentil soup')
    panel.querySelector<HTMLButtonElement>('[data-recipe-later]')!.click()
    await vi.waitFor(() => expect(reads).toBe(2))
    panel.querySelector<HTMLButtonElement>('[data-recipe-earlier]')!.click()
    await vi.waitFor(() => expect(reads).toBe(3))
    await app.settle()

    finish()

    await app.settle()
    await vi.waitFor(() => expect(readCoverAddress(app)).toContain(expected))
  })

  it('knows the copy of a recipe that arrived when the cookbook was loaded again', async () => {
    const app = await openBook({
      [`PUT ${bookPath}/order`]: () => {
        listed = [...listed, { ...makeCookbookItem(pieId, 'Leek pie'), shared: { isNew: false, commentCount: 0, foodConflicts: [], savedAs: 'copy-of-pie' } }]
        return makeRefusalResponse(409, 'cookbook-order-mismatch', 'The cookbook changed.')
      },
    })
    ;(await openPanel(app, 'Lentil soup')).querySelector<HTMLButtonElement>('[data-recipe-later]')!.click()
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(3))

    app.root.querySelector<HTMLButtonElement>('[aria-label="More for Leek pie"]')!.click()

    await vi.waitFor(() => expect(findPanel()?.querySelector('[data-shared-recipe-copied]')?.getAttribute('href')).toBe('/recipes/copy-of-pie'))
  })

  it('has one side panel at a time: the recipe’s closes for What’s new, and the other way round', async () => {
    const app = await openBook({
      [`GET ${base}/cookbook-activity`]: () => Response.json([]),
      [`GET ${base}/cookbook-activity/${bakeId}`]: () => Response.json({ entries: [] }),
    })
    await openPanel(app, 'Lentil soup')

    app.root.querySelector<HTMLButtonElement>('[data-activity-open]')!.click()
    await vi.waitFor(() => expect(document.body.querySelector('[data-activity-sheet]')).not.toBeNull())
    await vi.waitFor(() => expect(findPanel()).toBeNull())

    await openPanel(app, 'Lentil soup')
    await vi.waitFor(() => expect(document.body.querySelector('[data-activity-sheet]')).toBeNull())
  })
})

describe('the editor’s panel and questions while things take long or fail', () => {
  const closeByEscape = async () => {
    ;(document.activeElement ?? document.body).dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))
    await vi.waitFor(() => expect(findQuestion()).toBeNull())
  }
  const confirm = () => findQuestion()!.querySelector<HTMLButtonElement>('[data-take-out-confirm]')!
  const waitForCards = (app: App, count: number) => vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(count))

  it('keeps focus on the copy it made there, and ignores a press on it that comes at once', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`POST ${recipePath}/copy`]: () => Response.json({ ...soup, id: 'copy' }, { status: 201 }) })
    await waitForCards(app, 2)
    const panel = await openPanel(app, 'Lentil soup')
    const save = panel.querySelector<HTMLButtonElement>('[data-shared-recipe-copy]')!
    const findCopyLink = () => panel.querySelector<HTMLElement>('[data-shared-recipe-copied]')
    save.focus()
    save.click()
    await vi.waitFor(() => expect(document.activeElement).toBe(findCopyLink() ?? undefined))

    findCopyLink()!.click()
    await app.settle()
    expect(app.where().path).toBe(`/cookbooks/shared/${bakeId}`)

    vi.setSystemTime(Date.now() + 601)
    findCopyLink()!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/recipes/copy'))
  })

  it('leaves the question about another recipe open and ready when a slow take-out ends', async () => {
    let finish: () => void = () => {}
    const app = await open(`/cookbooks/shared/${bakeId}`, {
      [`DELETE ${recipePath}`]: () => new Promise<Response>((resolve) => (finish = () => resolve(new Response(null, { status: 204 })))),
    })
    await waitForCards(app, 2)
    await askToTakeOut(app, 'Lentil soup')
    confirm().click()
    await vi.waitFor(() => expect(findRequests(app, 'DELETE', recipePath)).toHaveLength(1))
    await closeByEscape()

    await askToTakeOut(app, 'Soda bread')
    expect(confirm().disabled).toBe(false)

    finish()
    await waitForCards(app, 1)
    await app.settle()
    expect(readText(findQuestion()!.querySelector('h2, [role="heading"]'))).toBe('Take “Soda bread” out?')
  })

  it('puts focus on the next card when the recipe had already gone', async () => {
    let listed = [makeCookbookItem(soupId, 'Lentil soup'), makeCookbookItem(breadId, 'Soda bread')]
    const app = await open(`/cookbooks/shared/${bakeId}`, {
      [`GET ${bookPath}`]: () => Response.json({ id: bakeId, name: 'Sunday lunches', householdName: 'Casey', role, recipes: listed, sections: [] }),
      [`DELETE ${recipePath}`]: () => {
        listed = listed.slice(1)
        return makeRefusalResponse(404, 'no-such-recipe', 'There is no such recipe.')
      },
    })
    await waitForCards(app, 2)
    await askToTakeOut(app, 'Lentil soup')

    confirm().click()

    await waitForCards(app, 1)
    await vi.waitFor(() => expect(document.activeElement?.getAttribute('aria-label')).toBe('More for Soda bread'))
  })

  it.each([
    ['Change order', '[data-order-done]'],
    ['Remove', '[data-shared-cookbook-remove-confirm]'],
  ])('closes an open panel for %s', async (item, shown) => {
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await waitForCards(app, 2)
    await openPanel(app, 'Lentil soup')

    await chooseFromMenu(findMenuButton(app.root, 'More for this cookbook')!, item)

    await vi.waitFor(() => expect(document.body.querySelector(shown)).not.toBeNull())
    await vi.waitFor(() => expect(findPanel()).toBeNull())
  })
})
