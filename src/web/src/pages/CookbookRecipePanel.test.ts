import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { type FakeCookbook, makeCookbookItem, makeCookbookServer, makeListedCookbook } from '@/test/cookbookFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { findDialog, findRequests, readText } from '@/test/queries'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast, pressUndo } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

const bookId = '44444444-0000-4000-8000-000000000001'
const soupsId = '66666666-0000-4000-8000-000000000001'
const bakesId = '66666666-0000-4000-8000-000000000002'
const base = `/api/households/${householdId}`
const bookPath = `${base}/cookbooks/${bookId}`

const lentils = makeCookbookItem('55555555-0000-4000-8000-000000000001', 'Lentil soup')
const stew = makeCookbookItem('55555555-0000-4000-8000-000000000002', 'Bean stew')
const bread = makeCookbookItem('55555555-0000-4000-8000-000000000003', 'Soda bread')

let cookbook: { id: string; name: string; recipes: ReturnType<typeof makeCookbookItem>[]; sections: { id: string; name: string; recipeIds: string[] }[] }
let cover: { recipeId: string; title: string; chosen: boolean } | undefined

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const noContent = () => new Response(null, { status: 204 })

function dropRecipe(id: string) {
  cookbook = {
    ...cookbook,
    recipes: cookbook.recipes.filter((recipe) => recipe.id !== id),
    sections: cookbook.sections.map((section) => ({ ...section, recipeIds: section.recipeIds.filter((other) => other !== id) })),
  }
  return noContent()
}

async function open(extra: Answers = {}, width = 1360) {
  stubViewport(width)
  stubContainerWidth(width - 240)
  const app = await mountRoutedApp(
    `/cookbooks/${bookId}`,
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${base}/cookbooks`]: () => Response.json([makeListedCookbook(bookId, 'Weeknights', { cover })]),
      [`GET ${bookPath}`]: () => Response.json(cookbook),
      [`PUT ${bookPath}/order`]: noContent,
      [`PUT ${bookPath}/recipes/${stew.id}`]: noContent,
      [`DELETE ${bookPath}/recipes/${stew.id}`]: () => dropRecipe(stew.id),
      [`PUT ${bookPath}/cover`]: async (request) => {
        const { recipeId } = (await request.json()) as { recipeId: string }
        cover = { recipeId, title: 'Bean stew', chosen: true }
        return noContent()
      },
      ...extra,
    },
    true,
  )
  await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-recipe]')).not.toBeNull())
  return app
}

type App = Awaited<ReturnType<typeof open>>
const findCard = (app: App, recipe: { id: string }) => app.root.querySelector<HTMLElement>(`[data-recipe-id="${recipe.id}"]`)!
const findMore = (app: App, title: string) => app.root.querySelector<HTMLButtonElement>(`button[aria-label="Move or remove ${title}"]`)!
const find = (hook: string) => findDialog()!.querySelector<HTMLButtonElement>(`[data-recipe-${hook}]`)!
const findSections = () => [...findDialog()!.querySelectorAll<HTMLButtonElement>('[role="radio"]')]
const titlesIn = (app: App, at: number) =>
  [...[...app.root.querySelectorAll('[data-recipe-list]')][at]!.querySelectorAll('[data-recipe-title]')].map((t) => readText(t))
const readOrder = async (app: App, at = 0) => findRequests(app, 'PUT', `${bookPath}/order`)[at]!.json()

async function openPanel(app: App, title: string) {
  findMore(app, title).click()
  await vi.waitFor(() => expect(readText(findDialog()?.querySelector('h2'))).toBe(title))
}

beforeEach(async () => {
  cookbook = {
    id: bookId,
    name: 'Weeknights',
    recipes: [lentils, stew, bread],
    sections: [
      { id: soupsId, name: 'Soups', recipeIds: [lentils.id, stew.id] },
      { id: bakesId, name: 'Bakes', recipeIds: [bread.id] },
    ],
  }
  cover = { recipeId: lentils.id, title: 'Lentil soup', chosen: false }
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('the panel of a recipe', () => {
  it('opens from the card, with the section chosen among No section and the sections, and marks the card beside the page', async () => {
    const app = await open()

    await openPanel(app, 'Bean stew')

    expect(findSections().map((r) => readText(r))).toEqual(['No section', 'Soups', 'Bakes'])
    expect(findSections().map((r) => r.getAttribute('aria-checked'))).toEqual(['false', 'true', 'false'])
    await vi.waitFor(() => expect(findCard(app, stew).hasAttribute('data-recipe-marked')).toBe(true))
    expect(findCard(app, lentils).hasAttribute('data-recipe-marked')).toBe(false)
  })

  it('has no Section when the cookbook has none', async () => {
    cookbook.sections = []
    const app = await open()

    await openPanel(app, 'Bean stew')

    expect(findSections()).toHaveLength(0)
  })

  it('saves a section at once, and arrows only move the focus', async () => {
    const app = await open()
    await openPanel(app, 'Bean stew')
    findSections()[1]!.focus()

    findSections()[1]!.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true, cancelable: true }))

    expect(document.activeElement).toBe(findSections()[2])
    await app.settle()
    expect(findRequests(app, 'PUT', `${bookPath}/order`)).toHaveLength(0)
    findSections()[2]!.click()
    await vi.waitFor(() => expect(findRequests(app, 'PUT', `${bookPath}/order`)).toHaveLength(1))
    expect(await readOrder(app)).toEqual({ recipeIds: [], sections: [{ id: soupsId, recipeIds: [lentils.id] }, { id: bakesId, recipeIds: [bread.id, stew.id] }] })
    expect(findSections().map((r) => r.getAttribute('aria-checked'))).toEqual(['false', 'false', 'true'])
  })

  it('moves a recipe earlier inside its section and is then off, never leaving the section', async () => {
    const app = await open()
    await openPanel(app, 'Bean stew')
    expect(find('later').disabled).toBe(true)

    find('earlier').click()

    await vi.waitFor(() => expect(titlesIn(app, 0)).toEqual(['Bean stew', 'Lentil soup']))
    expect(find('earlier').disabled).toBe(true)
    await vi.waitFor(() => expect(document.activeElement).toBe(find('later')))
    expect(await readOrder(app)).toEqual({ recipeIds: [], sections: [{ id: soupsId, recipeIds: [stew.id, lentils.id] }, { id: bakesId, recipeIds: [bread.id] }] })
  })

  it('makes the recipe the cover, and then says it is on it', async () => {
    const app = await open()
    await openPanel(app, 'Bean stew')
    expect(readText(find('cover-use'))).toBe('Use as the cover')

    find('cover-use').click()

    await vi.waitFor(() => expect(readText(find('cover-use'))).toBe('On the cover'))
    expect(find('cover-use').getAttribute('aria-disabled')).toBe('true')
    expect(await findRequests(app, 'PUT', `${bookPath}/cover`)[0]!.json()).toEqual({ recipeId: stew.id })
  })

  it('takes the recipe out, closes, and Undo puts it back in its section and place', async () => {
    const app = await open()
    await openPanel(app, 'Bean stew')
    expect(readText(find('remove'))).toBe('Take it out of Weeknights')

    find('remove').click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await expectToast('Bean stew is out of Weeknights.')
    await pressUndo()
    await vi.waitFor(() => expect(titlesIn(app, 0)).toEqual(['Lentil soup', 'Bean stew']))
    await vi.waitFor(() => expect(findRequests(app, 'PUT', `${bookPath}/order`)).toHaveLength(1))
    expect(await readOrder(app)).toEqual({ recipeIds: [], sections: [{ id: soupsId, recipeIds: [lentils.id, stew.id] }, { id: bakesId, recipeIds: [bread.id] }] })
  })

  it('says it is back but not in its place when the cookbook changed before Undo', async () => {
    const app = await open({
      [`PUT ${bookPath}/order`]: () => {
        cookbook = { ...cookbook, recipes: [bread, stew], sections: [] }
        return makeProblemResponse(409, 'cookbook-order-mismatch', 'The order no longer fits.')
      },
    })
    await openPanel(app, 'Bean stew')
    find('remove').click()

    await pressUndo()

    await vi.waitFor(() => expect(document.body.textContent).toContain('The cookbook changed, so it was loaded again. Bean stew is back, but not in its place.'))
    expect(titlesIn(app, 0)).toEqual(['Soda bread', 'Bean stew'])
  })

  it('follows the card whose button is pressed, and closes when its recipe leaves', async () => {
    let held = cookbook.recipes
    const app = await open({
      [`PUT ${bookPath}/order`]: () => {
        cookbook = { ...cookbook, recipes: held.filter((r) => r.id !== bread.id), sections: [cookbook.sections[0]!] }
        return makeProblemResponse(409, 'cookbook-order-mismatch', 'The order no longer fits.')
      },
    })
    held = cookbook.recipes
    await openPanel(app, 'Bean stew')

    await openPanel(app, 'Soda bread')
    findSections()[1]!.click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await expectToast('This cookbook changed, so it was loaded again.')
    expect(findCard(app, bread)).toBeNull()
  })

  it('shows what the server has and says why when a change is refused', async () => {
    const app = await open({ [`PUT ${bookPath}/order`]: () => makeProblemResponse(500, 'server-error', 'Something went wrong.') })
    await openPanel(app, 'Bean stew')

    find('earlier').click()

    await expectToast('put back as it was')
    expect(titlesIn(app, 0)).toEqual(['Lentil soup', 'Bean stew'])
  })

  it('loads the cookbook again when the cover names a recipe that has left it', async () => {
    const app = await open({
      [`PUT ${bookPath}/cover`]: () => {
        cookbook = { ...cookbook, recipes: [lentils, bread], sections: [] }
        return makeProblemResponse(404, 'no-such-recipe', 'There is no such recipe.')
      },
    })
    await openPanel(app, 'Bean stew')

    find('cover-use').click()

    await vi.waitFor(() => expect(findCard(app, stew)).toBeNull())
    await expectToast('loaded again')
  })

  it('closes when Add recipes is opened, so there is never a panel on a panel', async () => {
    const app = await open({ [`GET ${base}/recipes`]: () => Response.json([lentils, stew, bread]) })
    await openPanel(app, 'Bean stew')

    app.root.querySelector<HTMLButtonElement>('[data-add-recipes-open]')!.click()

    await vi.waitFor(() => expect([...document.body.querySelectorAll('[role="dialog"] h2')].map((h) => readText(h))).toEqual(['Add recipes']))
  })

  it('does not mark the card when the panel lies over the page', async () => {
    const app = await open({}, 1024)

    await openPanel(app, 'Bean stew')

    expect(findCard(app, stew).hasAttribute('data-recipe-marked')).toBe(false)
  })
})

describe('against a server that keeps what it is sent', () => {
  const recipes = [lentils, stew, bread]

  async function openKept(start: FakeCookbook, wrap: (answers: Answers) => Answers = () => ({})) {
    const server = makeCookbookServer(base, bookId, recipes, start)
    const app = await open({ ...server.answers, ...wrap(server.answers) })
    return { app, held: server.held }
  }
  const loose = (...of: { id: string }[]): FakeCookbook => ({ loose: of.map((r) => r.id), sections: [] })
  const countRequests = (app: App, method: string, path: string) => findRequests(app, method, path).length

  it('sends one removal for a double press, and Undo puts the recipe back in its place', async () => {
    let answer: () => void = () => {}
    const gate = new Promise<void>((resolve) => (answer = resolve))
    const path = `DELETE ${bookPath}/recipes/${lentils.id}`
    const { app, held } = await openKept({ loose: [bread.id], sections: [{ id: soupsId, name: 'Soups', recipeIds: [lentils.id, stew.id] }] }, (answers) => ({
      [path]: async (request) => {
        await gate
        return answers[path]!(request)
      },
    }))
    await openPanel(app, 'Lentil soup')

    find('remove').click()
    find('remove').click()
    answer()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await app.settle()
    expect(countRequests(app, 'DELETE', `${bookPath}/recipes/${lentils.id}`)).toBe(1)
    await pressUndo()
    await vi.waitFor(() => expect(held.sections[0]!.recipeIds).toEqual([lentils.id, stew.id]))
    expect(held.loose).toEqual([bread.id])
  })

  it('shows the new automatic cover after a change of order, without reading the cookbook again', async () => {
    const { app } = await openKept(loose(lentils, stew))
    await openPanel(app, 'Lentil soup')
    await vi.waitFor(() => expect(readText(find('cover-use'))).toBe('On the cover'))

    find('later').click()

    await vi.waitFor(() => expect(readText(find('cover-use'))).toBe('Use as the cover'))
    expect(countRequests(app, 'GET', bookPath)).toBe(1)
  })

  it('shows the recipe on the cover again once Undo has put the first one back', async () => {
    const { app } = await openKept(loose(lentils, stew))
    await openPanel(app, 'Lentil soup')
    find('remove').click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())

    await pressUndo()
    await vi.waitFor(() => expect(countRequests(app, 'PUT', `${bookPath}/order`)).toBe(1))
    await app.settle()
    await openPanel(app, 'Lentil soup')

    await vi.waitFor(() => expect(readText(find('cover-use'))).toBe('On the cover'))
  })

  it('keeps an order made since the recipe was taken out when Undo is pressed', async () => {
    const { app, held } = await openKept(loose(lentils, stew, bread))
    await openPanel(app, 'Lentil soup')
    find('remove').click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await app.router.push('/cookbooks')
    await app.settle()
    await app.router.push(`/cookbooks/${bookId}`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-recipe]')).not.toBeNull())
    await openPanel(app, 'Soda bread')
    find('earlier').click()
    await vi.waitFor(() => expect(held.loose).toEqual([bread.id, stew.id]))

    await pressUndo()

    await vi.waitFor(() => expect(held.loose).toEqual([lentils.id, bread.id, stew.id]))
  })

  it('says the recipe could not be put back and sends nothing when the cookbook cannot be read', async () => {
    let reads = 0
    const { app } = await openKept(loose(lentils, stew), (answers) => ({
      [`GET ${bookPath}`]: (request) => (++reads === 1 ? answers[`GET ${bookPath}`]!(request) : makeProblemResponse(500, 'server-error', 'Something went wrong.')),
    }))
    await openPanel(app, 'Lentil soup')
    find('remove').click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())

    await pressUndo()

    await expectToast('Lentil soup could not be put back.')
    expect(countRequests(app, 'PUT', `${bookPath}/recipes/${lentils.id}`)).toBe(0)
  })

  it('leaves a recipe that is already back where it is and sends nothing', async () => {
    const { app, held } = await openKept(loose(lentils, stew))
    await openPanel(app, 'Lentil soup')
    find('remove').click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    held.loose = [stew.id, lentils.id]

    await pressUndo()

    await vi.waitFor(() => expect(countRequests(app, 'GET', bookPath)).toBe(2))
    await app.settle()
    expect(countRequests(app, 'PUT', `${bookPath}/recipes/${lentils.id}`)).toBe(0)
    expect(countRequests(app, 'PUT', `${bookPath}/order`)).toBe(0)
  })

  it('puts the recipe last in no section when its section is gone by the time of Undo', async () => {
    const { app, held } = await openKept({ loose: [bread.id], sections: [{ id: soupsId, name: 'Soups', recipeIds: [lentils.id, stew.id] }] })
    await openPanel(app, 'Lentil soup')
    find('remove').click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    held.loose = [bread.id, stew.id]
    held.sections = []

    await pressUndo()

    await vi.waitFor(() => expect(held.loose).toEqual([bread.id, stew.id, lentils.id]))
  })

  it('keeps focus on Use as the cover once it is the cover', async () => {
    let chosen = lentils
    const { app } = await openKept(loose(lentils, stew), () => ({
      [`PUT ${bookPath}/cover`]: () => {
        chosen = stew
        return noContent()
      },
      [`GET ${base}/cookbooks`]: () =>
        Response.json([makeListedCookbook(bookId, 'Weeknights', { cover: { recipeId: chosen.id, title: chosen.title, chosen: true } })]),
    }))
    await openPanel(app, 'Bean stew')
    await vi.waitFor(() => expect(readText(find('cover-use'))).toBe('Use as the cover'))
    find('cover-use').focus()

    find('cover-use').click()

    await vi.waitFor(() => expect(readText(find('cover-use'))).toBe('On the cover'))
    await app.settle()
    expect(document.activeElement).toBe(find('cover-use'))
    expect(find('cover-use').disabled).toBe(false)
    expect(find('cover-use').getAttribute('aria-disabled')).toBe('true')
    find('cover-use').click()
    await app.settle()
    expect(countRequests(app, 'PUT', `${bookPath}/cover`)).toBe(1)
  })
})
