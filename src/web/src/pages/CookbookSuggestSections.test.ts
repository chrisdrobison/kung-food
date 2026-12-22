import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ModelUsageDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, readEntryNamed, findMenuButton, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, readText } from '@/test/queries'

const bookId = '44444444-0000-4000-8000-000000000001'
const soupsId = '66666666-0000-4000-8000-000000000001'
const base = `/api/households/${householdId}`
const bookPath = `${base}/cookbooks/${bookId}`

const makeItem = (id: string, title: string) => ({ id, title, createdAt: '2026-12-01T10:00:00Z', tags: [] as string[] })
const lentils = makeItem('55555555-0000-4000-8000-000000000001', 'Lentil soup')
const stew = makeItem('55555555-0000-4000-8000-000000000002', 'Bean stew')
const penne = makeItem('55555555-0000-4000-8000-000000000003', 'Penne bake')
const gnocchi = makeItem('55555555-0000-4000-8000-000000000004', 'Gnocchi')
const tart = makeItem('55555555-0000-4000-8000-000000000005', 'Apple tart')

const makeUsage = (over: Partial<ModelUsageDetail> = {}): ModelUsageDetail => ({ modelConfigured: true, budgetSpent: false, serverPaused: false, spentUsd: 0, capUsd: 1, calls: 0, resetsAt: '2027-01-01T00:00:00Z', ...over })

interface Book {
  id: string
  name: string
  recipes: ReturnType<typeof makeItem>[]
  sections: { id: string; name: string; recipeIds: string[] }[]
}
let cookbook: Book
let suggestion: { sectionId: string | null; name: string; recipeIds: string[] }[]

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/cookbooks`]: () => Response.json([]),
  [`GET ${base}/model-usage`]: () => Response.json(makeUsage()),
  [`GET ${bookPath}`]: () => Response.json(cookbook),
  [`POST ${bookPath}/section-suggestions`]: () => Response.json({ sections: suggestion }),
  ...extra,
})

async function open(extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(`/cookbooks/${bookId}`, buildAnswerRoutes(extra), true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-name]')).not.toBeNull())
  return app
}

type App = Awaited<ReturnType<typeof open>>
const requests = (app: App, method: string, path: string) => app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)
const bookMenu = (app: App) => findMenuButton(app.root, 'More for this cookbook')!
const summary = () => readText(findDialog()!.querySelector('[data-suggest-summary]'))
const row = (name: string) => findDialog()!.querySelector<HTMLElement>(`[data-suggest-section][data-section-name="${name}"]`)!
const sectionTick = (name: string) => row(name).querySelector<HTMLElement>('[role="checkbox"]')!
const findAllRecipeTicks = (name: string) => [...row(name).querySelectorAll<HTMLElement>('ul[aria-label] [role="checkbox"]')]
const checked = (el: HTMLElement) => el.getAttribute('aria-checked') === 'true'
const headings = (app: App) => [...app.root.querySelectorAll('[data-section-heading]')].map((h) => readText(h))
const announced = (app: App) => app.root.querySelector('[data-cookbook-announcement]')!.textContent
const button = (label: string) => [...findDialog()!.querySelectorAll('button')].find((b) => readText(b) === label) as HTMLButtonElement | undefined

async function openSheet(app: App) {
  await chooseFromMenu(bookMenu(app), 'Suggest sections')
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
}

async function openSuggested(app: App) {
  await openSheet(app)
  await vi.waitFor(() => expect(findDialog()!.querySelector('[data-suggest-sections]')).not.toBeNull())
}

beforeEach(async () => {
  cookbook = {
    id: bookId,
    name: 'Weeknights',
    recipes: [stew, penne, gnocchi, tart, lentils],
    sections: [{ id: soupsId, name: 'Soups', recipeIds: [lentils.id] }],
  }
  suggestion = [
    { sectionId: soupsId, name: 'Soups', recipeIds: [stew.id] },
    { sectionId: null, name: 'Pasta', recipeIds: [penne.id, gnocchi.id] },
  ]
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('Suggest sections in the cookbook menu', () => {
  it('is offered right after New section when a model is set up and two or more recipes are in no section', async () => {
    const app = await open()
    await vi.waitFor(async () => {
      await openMenu(bookMenu(app))
      expect(readEntryNamed('Suggest sections')).toBeDefined()
    })
    const names = [...document.body.querySelectorAll('[role="menuitem"]')].map((e) => readText(e))
    expect(names.indexOf('Suggest sections')).toBe(names.indexOf('New section') + 1)
  })

  it.each([
    ['no model is set up', () => Response.json(makeUsage({ modelConfigured: false }))],
    ['the budget is spent', () => Response.json(makeUsage({ budgetSpent: true }))],
    ['the usage cannot be read', () => makeProblemResponse(500, 'server-error', 'Broken.')],
  ])('is not offered when %s', async (_, model) => {
    const app = await open({ [`GET ${base}/model-usage`]: model })
    await vi.waitFor(() => expect(requests(app, 'GET', `${base}/model-usage`).length).toBeGreaterThan(0))
    await app.settle()

    await openMenu(bookMenu(app))

    expect(readEntryNamed('New section')).toBeDefined()
    expect(readEntryNamed('Suggest sections')).toBeUndefined()
  })

  it('is not offered with fewer than two recipes in no section', async () => {
    cookbook.recipes = [stew, lentils]
    const app = await open()
    await vi.waitFor(() => expect(requests(app, 'GET', `${base}/model-usage`).length).toBeGreaterThan(0))
    await app.settle()

    await openMenu(bookMenu(app))

    expect(readEntryNamed('Suggest sections')).toBeUndefined()
  })
})

describe('the suggest sections sheet', () => {
  it('asks as soon as it opens, says so with a status, then shows the sections, the recipes and what stays in no section', async () => {
    let answer: (response: Response) => void = () => {}
    const app = await open({ [`POST ${bookPath}/section-suggestions`]: () => new Promise<Response>((resolve) => (answer = resolve)) })

    await openSheet(app)

    expect(readText(findDialog()!.querySelector('h2'))).toBe('Suggest sections')
    expect(findDialog()!.querySelector('[role="status"]')!.textContent).toBe('Sorting the recipes…')
    answer(Response.json({ sections: suggestion }))
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-suggest-sections]')).not.toBeNull())
    expect(requests(app, 'POST', `${bookPath}/section-suggestions`)).toHaveLength(1)
    expect(summary()).toBe('3 of 4 recipes move into 2 sections.')
    expect(readText(row('Soups'))).toContain('1 recipe')
    expect(readText(row('Pasta'))).toContain('2 recipes')
    expect(readText(row('Pasta'))).toContain('New')
    expect(readText(row('Soups'))).not.toContain('New')
    expect(readText(findDialog()!.querySelector('[data-suggest-left-out] h3'))).toBe('Stay in no section')
    expect([...findDialog()!.querySelectorAll('[data-suggest-left-out] li')].map((li) => readText(li))).toEqual(['Apple tart'])
    expect(sectionTick('Pasta').getAttribute('aria-checked')).toBe('true')
    expect(findAllRecipeTicks('Pasta').every(checked)).toBe(true)
    expect(button('Use these sections')!.disabled).toBe(false)
  })

  it('leaves out the Stay in no section heading when the model left nothing out', async () => {
    cookbook.recipes = [stew, penne, lentils]
    suggestion = [{ sectionId: null, name: 'Mains', recipeIds: [stew.id, penne.id] }]
    const app = await open()

    await openSuggested(app)

    expect(findDialog()!.querySelector('[data-suggest-left-out]')).toBeNull()
    expect(summary()).toBe('2 of 2 recipes move into 1 section.')
  })

  it('keeps the section and its recipes ticked together and counts what moves, with the right singulars', async () => {
    const app = await open()
    await openSuggested(app)

    findAllRecipeTicks('Pasta')[0]!.click()
    await vi.waitFor(() => expect(summary()).toBe('2 of 4 recipes move into 2 sections.'))
    expect(checked(sectionTick('Pasta'))).toBe(true)

    findAllRecipeTicks('Pasta')[1]!.click()
    await vi.waitFor(() => expect(summary()).toBe('1 of 4 recipes moves into 1 section.'))
    expect(checked(sectionTick('Pasta'))).toBe(false)

    findAllRecipeTicks('Pasta')[1]!.click()
    await vi.waitFor(() => expect(checked(sectionTick('Pasta'))).toBe(true))
    expect(findAllRecipeTicks('Pasta').map(checked)).toEqual([false, true])

    sectionTick('Soups').click()
    await vi.waitFor(() => expect(summary()).toBe('1 of 4 recipes moves into 1 section.'))
    expect(findAllRecipeTicks('Soups').map(checked)).toEqual([false])
    sectionTick('Pasta').click()
    await vi.waitFor(() => expect(summary()).toBe('Nothing moves.'))
    expect(button('Use these sections')!.disabled).toBe(true)
    sectionTick('Pasta').click()
    await vi.waitFor(() => expect(summary()).toBe('2 of 4 recipes move into 1 section.'))
  })

  it('names the rename button and the name field for the section they belong to, and only a new section can be renamed', async () => {
    const app = await open()
    await openSuggested(app)

    expect(findDialog()!.querySelector('[aria-label="Rename Soups"]')).toBeNull()
    findDialog()!.querySelector<HTMLButtonElement>('[aria-label="Rename Pasta"]')!.click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('input[type="text"]')).not.toBeNull())
    const field = findDialog()!.querySelector<HTMLInputElement>('input[type="text"]')!
    expect(readText([...findDialog()!.querySelectorAll('label')].find((l) => l.getAttribute('for') === field.id))).toBe('Name of Pasta')
    expect(field.value).toBe('Pasta')
    app.type(field, 'Pasta and gnocchi')
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))

    await vi.waitFor(() => expect(findDialog()!.querySelector('[aria-label="Rename Pasta and gnocchi"]')).not.toBeNull())
    expect(readText(row('Pasta and gnocchi'))).toContain('Pasta and gnocchi')
    expect(findDialog()!.querySelector('[aria-label="Recipes for Pasta and gnocchi"]')).not.toBeNull()
  })

  it('keeps a name typed before moving on to another control, and leaves focus there', async () => {
    const app = await open()
    await openSuggested(app)
    findDialog()!.querySelector<HTMLButtonElement>('[aria-label="Rename Pasta"]')!.click()
    await vi.waitFor(() => expect(document.activeElement).toBe(findDialog()!.querySelector('input[type="text"]')))
    app.type(document.activeElement as HTMLInputElement, 'Noodles')

    button('Cancel')!.focus()

    await vi.waitFor(() => expect(findDialog()!.querySelector('[aria-label="Rename Noodles"]')).not.toBeNull())
    await app.settle()
    expect(document.activeElement).toBe(button('Cancel'))
  })

  it('reads the cookbook again when the suggestion names a recipe the page does not have yet', async () => {
    const pho = makeItem('55555555-0000-4000-8000-000000000006', 'Pho')
    const app = await open()
    cookbook = { ...cookbook, recipes: [stew, penne, gnocchi, tart, pho, lentils] }
    suggestion = [{ sectionId: soupsId, name: 'Soups', recipeIds: [stew.id, pho.id] }]

    await openSuggested(app)

    expect(findAllRecipeTicks('Soups')).toHaveLength(2)
    expect(readText(row('Soups'))).toContain('Pho')
    expect(summary()).toBe('2 of 5 recipes move into 1 section.')
  })

  it('shows no sections when there is nothing to suggest', async () => {
    suggestion = []
    const app = await open()
    await openSheet(app)

    await vi.waitFor(() => expect(readText(findDialog()!.querySelector('[data-suggest-none]'))).toBe('No sections to suggest.'))
  })

  it('shows a refusal in an alert and asks again with Try again', async () => {
    let calls = 0
    const app = await open({
      [`POST ${bookPath}/section-suggestions`]: () =>
        ++calls === 1 ? makeProblemResponse(503, 'model-unavailable', 'No model is available right now.') : Response.json({ sections: suggestion }),
    })
    await openSheet(app)

    await vi.waitFor(() => expect(readText(findDialog()!.querySelector('[role="alert"]'))).toContain('No model is available right now.'))
    button('Try again')!.click()

    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-suggest-sections]')).not.toBeNull())
    expect(calls).toBe(2)
  })

  it('forgets the suggestion when closed and ignores an answer that arrives after it was closed or reopened', async () => {
    const waiting: ((response: Response) => void)[] = []
    const app = await open({ [`POST ${bookPath}/section-suggestions`]: () => new Promise<Response>((resolve) => waiting.push(resolve)) })
    await openSheet(app)
    await vi.waitFor(() => expect(waiting).toHaveLength(1))
    button('Cancel')?.click()
    findDialog()!.querySelector<HTMLButtonElement>('button[aria-label]')!.click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())

    await openSheet(app)
    await vi.waitFor(() => expect(waiting).toHaveLength(2))
    waiting[0]!(Response.json({ sections: [{ sectionId: null, name: 'Stale', recipeIds: [stew.id, penne.id] }] }))
    await app.settle()
    expect(findDialog()!.querySelector('[data-suggest-sections]')).toBeNull()
    waiting[1]!(Response.json({ sections: suggestion }))

    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-suggest-sections]')).not.toBeNull())
    expect(readText(findDialog())).not.toContain('Stale')
  })
})

describe('using the suggested sections', () => {
  it('sends only what is ticked with the names as edited, shows the new sections, announces it, closes and focuses the first section touched', async () => {
    const madeId = '66666666-0000-4000-8000-000000000009'
    const app = await open({
      [`POST ${bookPath}/sections/accepted`]: () =>
        Response.json([
          { id: soupsId, name: 'Soups', recipeIds: [lentils.id, stew.id] },
          { id: madeId, name: 'Noodles', recipeIds: [penne.id] },
        ]),
    })
    await openSuggested(app)
    findAllRecipeTicks('Pasta')[1]!.click()
    await vi.waitFor(() => expect(summary()).toBe('2 of 4 recipes move into 2 sections.'))
    findDialog()!.querySelector<HTMLButtonElement>('[aria-label="Rename Pasta"]')!.click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('input[type="text"]')).not.toBeNull())
    const field = findDialog()!.querySelector<HTMLInputElement>('input[type="text"]')!
    app.type(field, 'Noodles')
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))
    await vi.waitFor(() => expect(row('Noodles')).not.toBeNull())

    button('Use these sections')!.click()

    await vi.waitFor(() => expect(headings(app)).toEqual(['Soups 2', 'Noodles 1']))
    expect(await requests(app, 'POST', `${bookPath}/sections/accepted`)[0]!.json()).toEqual({
      sections: [
        { sectionId: soupsId, name: 'Soups', recipeIds: [stew.id] },
        { sectionId: null, name: 'Noodles', recipeIds: [penne.id] },
      ],
    })
    await vi.waitFor(() => expect(announced(app)).toBe('2 recipes moved into 2 sections.'))
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await vi.waitFor(() => expect(readText(document.activeElement)).toBe('Soups 2'))
    const loose = [...app.root.querySelectorAll('[data-recipe-list]')][0]!
    expect([...loose.querySelectorAll('[data-recipe-title]')].map((t) => readText(t))).toEqual(['Gnocchi', 'Apple tart'])
  })

  it('focuses the new section when only new sections were chosen', async () => {
    const madeId = '66666666-0000-4000-8000-000000000009'
    const app = await open({
      [`POST ${bookPath}/sections/accepted`]: () =>
        Response.json([
          { id: soupsId, name: 'Soups', recipeIds: [lentils.id] },
          { id: madeId, name: 'Pasta', recipeIds: [penne.id, gnocchi.id] },
        ]),
    })
    await openSuggested(app)
    sectionTick('Soups').click()
    await vi.waitFor(() => expect(summary()).toBe('2 of 4 recipes move into 1 section.'))

    button('Use these sections')!.click()

    await vi.waitFor(() => expect(announced(app)).toBe('2 recipes moved into 1 section.'))
    await vi.waitFor(() => expect(readText(document.activeElement)).toBe('Pasta 2'))
  })

  it('loads the cookbook again, closes the sheet and says so when someone else changed it', async () => {
    let reads = 0
    const app = await open({
      [`GET ${bookPath}`]: () => {
        if (++reads > 1) cookbook = { ...cookbook, recipes: [lentils, stew, gnocchi, tart], sections: [{ id: soupsId, name: 'Soups', recipeIds: [lentils.id, stew.id] }] }
        return Response.json(cookbook)
      },
      [`POST ${bookPath}/sections/accepted`]: () => makeProblemResponse(409, 'cookbook-sections-mismatch', 'Those sections no longer fit the cookbook.'),
    })
    await openSuggested(app)

    button('Use these sections')!.click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await expectToast('Someone else changed this cookbook, so it was loaded again. Your change was not saved.')
    expect(headings(app)).toEqual(['Soups 2'])
  })

  it('keeps the sheet open with its ticks and names when the server refuses a name', async () => {
    const app = await open({ [`POST ${bookPath}/sections/accepted`]: () => makeProblemResponse(409, 'cookbook-section-name-taken', 'Another section of the cookbook has that name.') })
    await openSuggested(app)
    findAllRecipeTicks('Pasta')[0]!.click()
    await vi.waitFor(() => expect(summary()).toBe('2 of 4 recipes move into 2 sections.'))

    button('Use these sections')!.click()

    await expectToast('Another section of the cookbook has that name.')
    expect(summary()).toBe('2 of 4 recipes move into 2 sections.')
    expect(findAllRecipeTicks('Pasta').map(checked)).toEqual([false, true])
    expect(headings(app)).toEqual(['Soups 1'])
  })
})
