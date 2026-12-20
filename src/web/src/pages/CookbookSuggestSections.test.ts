import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ModelUsageDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, problem } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, entryNamed, menuButton, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const bookId = '44444444-0000-4000-8000-000000000001'
const soupsId = '66666666-0000-4000-8000-000000000001'
const base = `/api/households/${householdId}`
const bookPath = `${base}/cookbooks/${bookId}`

const item = (id: string, title: string) => ({ id, title, createdAt: '2026-12-01T10:00:00Z', tags: [] as string[] })
const lentils = item('55555555-0000-4000-8000-000000000001', 'Lentil soup')
const stew = item('55555555-0000-4000-8000-000000000002', 'Bean stew')
const penne = item('55555555-0000-4000-8000-000000000003', 'Penne bake')
const gnocchi = item('55555555-0000-4000-8000-000000000004', 'Gnocchi')
const tart = item('55555555-0000-4000-8000-000000000005', 'Apple tart')

const usage = (over: Partial<ModelUsageDetail> = {}): ModelUsageDetail => ({ modelConfigured: true, budgetSpent: false, serverPaused: false, spentUsd: 0, capUsd: 1, calls: 0, resetsAt: '2027-01-01T00:00:00Z', ...over })

interface Book {
  id: string
  name: string
  recipes: ReturnType<typeof item>[]
  sections: { id: string; name: string; recipeIds: string[] }[]
}
let cookbook: Book
let suggestion: { sectionId: string | null; name: string; recipeIds: string[] }[]

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const answers = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/cookbooks`]: () => Response.json([]),
  [`GET ${base}/model-usage`]: () => Response.json(usage()),
  [`GET ${bookPath}`]: () => Response.json(cookbook),
  [`POST ${bookPath}/section-suggestions`]: () => Response.json({ sections: suggestion }),
  ...extra,
})

async function open(extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(`/cookbooks/${bookId}`, answers(extra), true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-name]')).not.toBeNull())
  return app
}

type App = Awaited<ReturnType<typeof open>>
const sheet = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const requests = (app: App, method: string, path: string) => app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)
const bookMenu = (app: App) => menuButton(app.root, 'More for this cookbook')!
const summary = () => text(sheet()!.querySelector('[data-suggest-summary]'))
const row = (name: string) => sheet()!.querySelector<HTMLElement>(`[data-suggest-section][data-section-name="${name}"]`)!
const sectionTick = (name: string) => row(name).querySelector<HTMLElement>('[role="checkbox"]')!
const recipeTicks = (name: string) => [...row(name).querySelectorAll<HTMLElement>('ul[aria-label] [role="checkbox"]')]
const checked = (el: HTMLElement) => el.getAttribute('aria-checked') === 'true'
const headings = (app: App) => [...app.root.querySelectorAll('[data-section-heading]')].map((h) => text(h))
const announced = (app: App) => app.root.querySelector('[data-cookbook-announcement]')!.textContent
const button = (label: string) => [...sheet()!.querySelectorAll('button')].find((b) => text(b) === label) as HTMLButtonElement | undefined

async function openSheet(app: App) {
  await chooseFromMenu(bookMenu(app), 'Suggest sections')
  await vi.waitFor(() => expect(sheet()).not.toBeNull())
}

async function openSuggested(app: App) {
  await openSheet(app)
  await vi.waitFor(() => expect(sheet()!.querySelector('[data-suggest-sections]')).not.toBeNull())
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
      expect(entryNamed('Suggest sections')).toBeDefined()
    })
    const names = [...document.body.querySelectorAll('[role="menuitem"]')].map((e) => text(e))
    expect(names.indexOf('Suggest sections')).toBe(names.indexOf('New section') + 1)
  })

  it.each([
    ['no model is set up', () => Response.json(usage({ modelConfigured: false }))],
    ['the budget is spent', () => Response.json(usage({ budgetSpent: true }))],
    ['the usage cannot be read', () => problem(500, 'server-error', 'Broken.')],
  ])('is not offered when %s', async (_, model) => {
    const app = await open({ [`GET ${base}/model-usage`]: model })
    await vi.waitFor(() => expect(requests(app, 'GET', `${base}/model-usage`).length).toBeGreaterThan(0))
    await app.settle()

    await openMenu(bookMenu(app))

    expect(entryNamed('New section')).toBeDefined()
    expect(entryNamed('Suggest sections')).toBeUndefined()
  })

  it('is not offered with fewer than two recipes in no section', async () => {
    cookbook.recipes = [stew, lentils]
    const app = await open()
    await vi.waitFor(() => expect(requests(app, 'GET', `${base}/model-usage`).length).toBeGreaterThan(0))
    await app.settle()

    await openMenu(bookMenu(app))

    expect(entryNamed('Suggest sections')).toBeUndefined()
  })
})

describe('the suggest sections sheet', () => {
  it('asks as soon as it opens, says so with a status, then shows the sections, the recipes and what stays in no section', async () => {
    let answer: (response: Response) => void = () => {}
    const app = await open({ [`POST ${bookPath}/section-suggestions`]: () => new Promise<Response>((resolve) => (answer = resolve)) })

    await openSheet(app)

    expect(text(sheet()!.querySelector('h2'))).toBe('Suggest sections')
    expect(sheet()!.querySelector('[role="status"]')!.textContent).toBe('Sorting the recipes…')
    answer(Response.json({ sections: suggestion }))
    await vi.waitFor(() => expect(sheet()!.querySelector('[data-suggest-sections]')).not.toBeNull())
    expect(requests(app, 'POST', `${bookPath}/section-suggestions`)).toHaveLength(1)
    expect(summary()).toBe('3 of 4 recipes move into 2 sections.')
    expect(text(row('Soups'))).toContain('1 recipe')
    expect(text(row('Pasta'))).toContain('2 recipes')
    expect(text(row('Pasta'))).toContain('New')
    expect(text(row('Soups'))).not.toContain('New')
    expect(text(sheet()!.querySelector('[data-suggest-left-out] h3'))).toBe('Stay in no section')
    expect([...sheet()!.querySelectorAll('[data-suggest-left-out] li')].map((li) => text(li))).toEqual(['Apple tart'])
    expect(sectionTick('Pasta').getAttribute('aria-checked')).toBe('true')
    expect(recipeTicks('Pasta').every(checked)).toBe(true)
    expect(button('Use these sections')!.disabled).toBe(false)
  })

  it('leaves out the Stay in no section heading when the model left nothing out', async () => {
    cookbook.recipes = [stew, penne, lentils]
    suggestion = [{ sectionId: null, name: 'Mains', recipeIds: [stew.id, penne.id] }]
    const app = await open()

    await openSuggested(app)

    expect(sheet()!.querySelector('[data-suggest-left-out]')).toBeNull()
    expect(summary()).toBe('2 of 2 recipes move into 1 section.')
  })

  it('keeps the section and its recipes ticked together and counts what moves, with the right singulars', async () => {
    const app = await open()
    await openSuggested(app)

    recipeTicks('Pasta')[0]!.click()
    await vi.waitFor(() => expect(summary()).toBe('2 of 4 recipes move into 2 sections.'))
    expect(checked(sectionTick('Pasta'))).toBe(true)

    recipeTicks('Pasta')[1]!.click()
    await vi.waitFor(() => expect(summary()).toBe('1 of 4 recipes moves into 1 section.'))
    expect(checked(sectionTick('Pasta'))).toBe(false)

    recipeTicks('Pasta')[1]!.click()
    await vi.waitFor(() => expect(checked(sectionTick('Pasta'))).toBe(true))
    expect(recipeTicks('Pasta').map(checked)).toEqual([false, true])

    sectionTick('Soups').click()
    await vi.waitFor(() => expect(summary()).toBe('1 of 4 recipes moves into 1 section.'))
    expect(recipeTicks('Soups').map(checked)).toEqual([false])
    sectionTick('Pasta').click()
    await vi.waitFor(() => expect(summary()).toBe('Nothing moves.'))
    expect(button('Use these sections')!.disabled).toBe(true)
    sectionTick('Pasta').click()
    await vi.waitFor(() => expect(summary()).toBe('2 of 4 recipes move into 1 section.'))
  })

  it('names the rename button and the name field for the section they belong to, and only a new section can be renamed', async () => {
    const app = await open()
    await openSuggested(app)

    expect(sheet()!.querySelector('[aria-label="Rename Soups"]')).toBeNull()
    sheet()!.querySelector<HTMLButtonElement>('[aria-label="Rename Pasta"]')!.click()
    await vi.waitFor(() => expect(sheet()!.querySelector('input[type="text"]')).not.toBeNull())
    const field = sheet()!.querySelector<HTMLInputElement>('input[type="text"]')!
    expect(text([...sheet()!.querySelectorAll('label')].find((l) => l.getAttribute('for') === field.id))).toBe('Name of Pasta')
    expect(field.value).toBe('Pasta')
    app.type(field, 'Pasta and gnocchi')
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))

    await vi.waitFor(() => expect(sheet()!.querySelector('[aria-label="Rename Pasta and gnocchi"]')).not.toBeNull())
    expect(text(row('Pasta and gnocchi'))).toContain('Pasta and gnocchi')
    expect(sheet()!.querySelector('[aria-label="Recipes for Pasta and gnocchi"]')).not.toBeNull()
  })

  it('keeps a name typed before moving on to another control, and leaves focus there', async () => {
    const app = await open()
    await openSuggested(app)
    sheet()!.querySelector<HTMLButtonElement>('[aria-label="Rename Pasta"]')!.click()
    await vi.waitFor(() => expect(document.activeElement).toBe(sheet()!.querySelector('input[type="text"]')))
    app.type(document.activeElement as HTMLInputElement, 'Noodles')

    button('Cancel')!.focus()

    await vi.waitFor(() => expect(sheet()!.querySelector('[aria-label="Rename Noodles"]')).not.toBeNull())
    await app.settle()
    expect(document.activeElement).toBe(button('Cancel'))
  })

  it('reads the cookbook again when the suggestion names a recipe the page does not have yet', async () => {
    const pho = item('55555555-0000-4000-8000-000000000006', 'Pho')
    const app = await open()
    cookbook = { ...cookbook, recipes: [stew, penne, gnocchi, tart, pho, lentils] }
    suggestion = [{ sectionId: soupsId, name: 'Soups', recipeIds: [stew.id, pho.id] }]

    await openSuggested(app)

    expect(recipeTicks('Soups')).toHaveLength(2)
    expect(text(row('Soups'))).toContain('Pho')
    expect(summary()).toBe('2 of 5 recipes move into 1 section.')
  })

  it('shows no sections when there is nothing to suggest', async () => {
    suggestion = []
    const app = await open()
    await openSheet(app)

    await vi.waitFor(() => expect(text(sheet()!.querySelector('[data-suggest-none]'))).toBe('No sections to suggest.'))
  })

  it('shows a refusal in an alert and asks again with Try again', async () => {
    let calls = 0
    const app = await open({
      [`POST ${bookPath}/section-suggestions`]: () =>
        ++calls === 1 ? problem(503, 'model-unavailable', 'No model is available right now.') : Response.json({ sections: suggestion }),
    })
    await openSheet(app)

    await vi.waitFor(() => expect(text(sheet()!.querySelector('[role="alert"]'))).toContain('No model is available right now.'))
    button('Try again')!.click()

    await vi.waitFor(() => expect(sheet()!.querySelector('[data-suggest-sections]')).not.toBeNull())
    expect(calls).toBe(2)
  })

  it('forgets the suggestion when closed and ignores an answer that arrives after it was closed or reopened', async () => {
    const waiting: ((response: Response) => void)[] = []
    const app = await open({ [`POST ${bookPath}/section-suggestions`]: () => new Promise<Response>((resolve) => waiting.push(resolve)) })
    await openSheet(app)
    await vi.waitFor(() => expect(waiting).toHaveLength(1))
    button('Cancel')?.click()
    sheet()!.querySelector<HTMLButtonElement>('button[aria-label]')!.click()
    await vi.waitFor(() => expect(sheet()).toBeNull())

    await openSheet(app)
    await vi.waitFor(() => expect(waiting).toHaveLength(2))
    waiting[0]!(Response.json({ sections: [{ sectionId: null, name: 'Stale', recipeIds: [stew.id, penne.id] }] }))
    await app.settle()
    expect(sheet()!.querySelector('[data-suggest-sections]')).toBeNull()
    waiting[1]!(Response.json({ sections: suggestion }))

    await vi.waitFor(() => expect(sheet()!.querySelector('[data-suggest-sections]')).not.toBeNull())
    expect(text(sheet())).not.toContain('Stale')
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
    recipeTicks('Pasta')[1]!.click()
    await vi.waitFor(() => expect(summary()).toBe('2 of 4 recipes move into 2 sections.'))
    sheet()!.querySelector<HTMLButtonElement>('[aria-label="Rename Pasta"]')!.click()
    await vi.waitFor(() => expect(sheet()!.querySelector('input[type="text"]')).not.toBeNull())
    const field = sheet()!.querySelector<HTMLInputElement>('input[type="text"]')!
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
    await vi.waitFor(() => expect(sheet()).toBeNull())
    await vi.waitFor(() => expect(text(document.activeElement)).toBe('Soups 2'))
    const loose = [...app.root.querySelectorAll('[data-recipe-list]')][0]!
    expect([...loose.querySelectorAll('[data-recipe-title]')].map((t) => text(t))).toEqual(['Gnocchi', 'Apple tart'])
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
    await vi.waitFor(() => expect(text(document.activeElement)).toBe('Pasta 2'))
  })

  it('loads the cookbook again, closes the sheet and says so when someone else changed it', async () => {
    let reads = 0
    const app = await open({
      [`GET ${bookPath}`]: () => {
        if (++reads > 1) cookbook = { ...cookbook, recipes: [lentils, stew, gnocchi, tart], sections: [{ id: soupsId, name: 'Soups', recipeIds: [lentils.id, stew.id] }] }
        return Response.json(cookbook)
      },
      [`POST ${bookPath}/sections/accepted`]: () => problem(409, 'cookbook-sections-mismatch', 'Those sections no longer fit the cookbook.'),
    })
    await openSuggested(app)

    button('Use these sections')!.click()

    await vi.waitFor(() => expect(sheet()).toBeNull())
    await vi.waitFor(() =>
      expect(text(app.root.querySelector('[data-cookbook-problem]'))).toBe('Someone else changed this cookbook, so it was loaded again. Your change was not saved.'),
    )
    expect(headings(app)).toEqual(['Soups 2'])
  })

  it('keeps the sheet open with its ticks and names when the server refuses a name', async () => {
    const app = await open({ [`POST ${bookPath}/sections/accepted`]: () => problem(409, 'cookbook-section-name-taken', 'Another section of the cookbook has that name.') })
    await openSuggested(app)
    recipeTicks('Pasta')[0]!.click()
    await vi.waitFor(() => expect(summary()).toBe('2 of 4 recipes move into 2 sections.'))

    button('Use these sections')!.click()

    await vi.waitFor(() => expect(text(sheet()!.querySelector('[data-suggest-refusal]'))).toContain('Another section of the cookbook has that name.'))
    expect(summary()).toBe('2 of 4 recipes move into 2 sections.')
    expect(recipeTicks('Pasta').map(checked)).toEqual([false, true])
    expect(headings(app)).toEqual(['Soups 1'])
    expect(app.root.querySelector('[data-cookbook-problem]')).toBeNull()
  })
})
