import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, findEntryNamed, findMenuButton, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, findRequests, readText } from '@/test/queries'
import { makeCookbookItem } from '@/test/cookbookFakes'
import { makeUsage } from '@/test/modelUsageFakes'

const bookId = '44444444-0000-4000-8000-000000000001'
const base = `/api/households/${householdId}`
const bookPath = `${base}/cookbooks/${bookId}`

const lentils = { ...makeCookbookItem('55555555-0000-4000-8000-000000000001', 'Lentil soup'), tags: ['Soup'] }
const stew = makeCookbookItem('55555555-0000-4000-8000-000000000002', 'Bean stew')
const penne = makeCookbookItem('55555555-0000-4000-8000-000000000003', 'Penne bake')
const gnocchi = makeCookbookItem('55555555-0000-4000-8000-000000000004', 'Gnocchi')
const tart = makeCookbookItem('55555555-0000-4000-8000-000000000005', 'Apple tart')

interface Book {
  id: string
  name: string
  recipes: ReturnType<typeof makeCookbookItem>[]
  sections: { id: string; name: string; recipeIds: string[] }[]
}
let cookbook: Book
let suggestion: { label: string; isNew: boolean; recipes: { id: string; title: string }[] }[]

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/cookbooks`]: () => Response.json([]),
  [`GET ${base}/model-usage`]: () => Response.json(makeUsage()),
  [`GET ${bookPath}`]: () => Response.json(cookbook),
  [`GET ${base}/recipes`]: () => Response.json(cookbook.recipes),
  [`POST ${bookPath}/tag-suggestions`]: () => Response.json({ tags: suggestion }),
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
const bookMenu = (app: App) => findMenuButton(app.root, 'More for this cookbook')!
const summary = () => readText(findDialog()!.querySelector('[data-suggest-summary]'))
const row = (label: string) => findDialog()!.querySelector<HTMLElement>(`[data-suggest-tag][data-tag-label="${label}"]`)!
const tagTick = (label: string) => row(label).querySelector<HTMLElement>('[role="checkbox"]')!
const findRecipeTicks = (label: string) => [...row(label).querySelectorAll<HTMLElement>('ul[aria-label] [role="checkbox"]')]
const checked = (el: HTMLElement) => el.getAttribute('aria-checked') === 'true'
const button = (label: string) => [...findDialog()!.querySelectorAll('button')].find((b) => readText(b) === label) as HTMLButtonElement | undefined

async function openSheet(app: App) {
  await chooseFromMenu(bookMenu(app), 'Suggest tags')
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
}

async function openSuggested(app: App) {
  await openSheet(app)
  await vi.waitFor(() => expect(findDialog()!.querySelector('[data-suggest-tags]')).not.toBeNull())
}

beforeEach(async () => {
  cookbook = {
    id: bookId,
    name: 'Weeknights',
    recipes: [stew, penne, gnocchi, tart, lentils],
    sections: [],
  }
  suggestion = [
    { label: 'Soup', isNew: false, recipes: [{ id: stew.id, title: stew.title }] },
    {
      label: 'Pasta',
      isNew: true,
      recipes: [
        { id: penne.id, title: penne.title },
        { id: gnocchi.id, title: gnocchi.title },
      ],
    },
  ]
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('Suggest tags in the cookbook menu', () => {
  it('is offered right after Edit cookbook when a model is set up and the cookbook has a recipe', async () => {
    const app = await open()
    await vi.waitFor(async () => {
      await openMenu(bookMenu(app))
      expect(findEntryNamed('Suggest tags')).toBeDefined()
    })
    const names = [...document.body.querySelectorAll('[role="menuitem"]')].map((e) => readText(e))
    expect(names.indexOf('Suggest tags')).toBe(names.indexOf('Edit cookbook') + 1)
  })

  it.each([
    ['no model is set up', () => Response.json(makeUsage({ modelConfigured: false }))],
    ['the budget is spent', () => Response.json(makeUsage({ budgetSpent: true }))],
  ])('is not offered when %s', async (_, model) => {
    const app = await open({ [`GET ${base}/model-usage`]: model })
    await vi.waitFor(() => expect(findRequests(app, 'GET', `${base}/model-usage`).length).toBeGreaterThan(0))
    await app.settle()

    await openMenu(bookMenu(app))

    expect(findEntryNamed('Edit cookbook')).toBeDefined()
    expect(findEntryNamed('Suggest tags')).toBeUndefined()
  })

  it('is not offered when the cookbook has no recipe', async () => {
    cookbook.recipes = []
    const app = await open()
    await vi.waitFor(() => expect(findRequests(app, 'GET', `${base}/model-usage`).length).toBeGreaterThan(0))
    await app.settle()

    await openMenu(bookMenu(app))

    expect(findEntryNamed('Suggest tags')).toBeUndefined()
  })
})

describe('the suggested tags sheet', () => {
  it('asks as soon as it opens, says so with a status, then lists each tag with its mark, count and recipes, all ticked', async () => {
    let answer: (response: Response) => void = () => {}
    const app = await open({ [`POST ${bookPath}/tag-suggestions`]: () => new Promise<Response>((resolve) => (answer = resolve)) })

    await openSheet(app)

    expect(readText(findDialog()!.querySelector('h2'))).toBe('Suggested tags')
    expect(findDialog()!.querySelector('[role="status"]')!.textContent).toBe('Finding tags…')
    answer(Response.json({ tags: suggestion }))
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-suggest-tags]')).not.toBeNull())
    expect(findRequests(app, 'POST', `${bookPath}/tag-suggestions`)).toHaveLength(1)
    expect(summary()).toBe('2 tags go on 3 recipes.')
    expect(readText(row('Soup'))).toContain('1 recipe')
    expect(readText(row('Pasta'))).toContain('2 recipes')
    expect(readText(row('Pasta'))).toContain('New')
    expect(readText(row('Soup'))).not.toContain('New')
    expect(tagTick('Pasta').getAttribute('aria-checked')).toBe('true')
    expect(findRecipeTicks('Pasta').every(checked)).toBe(true)
    expect(button('Add tags')!.disabled).toBe(false)
  })

  it('keeps the tag and its recipes ticked together and counts what is added, with the right singulars', async () => {
    const app = await open()
    await openSuggested(app)

    findRecipeTicks('Pasta')[0]!.click()
    await vi.waitFor(() => expect(summary()).toBe('2 tags go on 2 recipes.'))
    expect(checked(tagTick('Pasta'))).toBe(true)

    findRecipeTicks('Pasta')[1]!.click()
    await vi.waitFor(() => expect(summary()).toBe('1 tag goes on 1 recipe.'))
    expect(checked(tagTick('Pasta'))).toBe(false)

    tagTick('Soup').click()
    await vi.waitFor(() => expect(summary()).toBe('Nothing is added.'))
    expect(button('Add tags')!.disabled).toBe(true)
    tagTick('Pasta').click()
    await vi.waitFor(() => expect(summary()).toBe('1 tag goes on 2 recipes.'))
  })

  it('counts a recipe once when it is ticked under two tags', async () => {
    suggestion = [
      { label: 'Soup', isNew: false, recipes: [{ id: stew.id, title: stew.title }] },
      { label: 'Quick', isNew: true, recipes: [{ id: stew.id, title: stew.title }, { id: penne.id, title: penne.title }] },
    ]
    const app = await open()

    await openSuggested(app)

    expect(summary()).toBe('2 tags go on 2 recipes.')
  })

  it('names the rename button and the field for the tag they belong to, and only a new tag can be renamed', async () => {
    const app = await open()
    await openSuggested(app)

    expect(findDialog()!.querySelector('[aria-label="Rename Soup"]')).toBeNull()
    findDialog()!.querySelector<HTMLButtonElement>('[aria-label="Rename Pasta"]')!.click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('input[type="text"]')).not.toBeNull())
    const field = findDialog()!.querySelector<HTMLInputElement>('input[type="text"]')!
    expect(readText([...findDialog()!.querySelectorAll('label')].find((l) => l.getAttribute('for') === field.id))).toBe('Name of Pasta')
    expect(field.value).toBe('Pasta')
    app.type(field, 'Noodles')
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))

    await vi.waitFor(() => expect(findDialog()!.querySelector('[aria-label="Rename Noodles"]')).not.toBeNull())
    expect(findDialog()!.querySelector('[aria-label="Recipes for Noodles"]')).not.toBeNull()
  })

  it('shows no tags when there is nothing to suggest', async () => {
    suggestion = []
    const app = await open()
    await openSheet(app)

    await vi.waitFor(() => expect(readText(findDialog()!.querySelector('[data-suggest-none]'))).toBe('No tags to suggest.'))
  })

  it('shows a refusal in an alert and asks again with Try again', async () => {
    let calls = 0
    const app = await open({
      [`POST ${bookPath}/tag-suggestions`]: () => (++calls === 1 ? makeProblemResponse(503, 'model-unavailable', 'No model is available right now.') : Response.json({ tags: suggestion })),
    })
    await openSheet(app)

    await vi.waitFor(() => expect(readText(findDialog()!.querySelector('[role="alert"]'))).toContain('No model is available right now.'))
    button('Try again')!.click()

    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-suggest-tags]')).not.toBeNull())
    expect(calls).toBe(2)
  })

  it('ignores an answer that arrives after the sheet was closed and reopened', async () => {
    const waiting: ((response: Response) => void)[] = []
    const app = await open({ [`POST ${bookPath}/tag-suggestions`]: () => new Promise<Response>((resolve) => waiting.push(resolve)) })
    await openSheet(app)
    await vi.waitFor(() => expect(waiting).toHaveLength(1))
    findDialog()!.querySelector<HTMLButtonElement>('button[aria-label]')!.click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())

    await openSheet(app)
    await vi.waitFor(() => expect(waiting).toHaveLength(2))
    waiting[0]!(Response.json({ tags: [{ label: 'Stale', isNew: true, recipes: [{ id: stew.id, title: 'Bean stew' }, { id: penne.id, title: 'Penne bake' }] }] }))
    await app.settle()
    expect(findDialog()!.querySelector('[data-suggest-tags]')).toBeNull()
    waiting[1]!(Response.json({ tags: suggestion }))

    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-suggest-tags]')).not.toBeNull())
    expect(readText(findDialog())).not.toContain('Stale')
  })
})

describe('adding the suggested tags', () => {
  it('sends only what is ticked with the labels as edited, closes, reads the cookbook and the list again and says so', async () => {
    const app = await open({ [`POST ${bookPath}/tags/accepted`]: () => Response.json({ recipes: 2 }) })
    await openSuggested(app)
    findRecipeTicks('Pasta')[1]!.click()
    await vi.waitFor(() => expect(summary()).toBe('2 tags go on 2 recipes.'))
    findDialog()!.querySelector<HTMLButtonElement>('[aria-label="Rename Pasta"]')!.click()
    await vi.waitFor(() => expect(findDialog()!.querySelector('input[type="text"]')).not.toBeNull())
    const field = findDialog()!.querySelector<HTMLInputElement>('input[type="text"]')!
    app.type(field, 'Noodles')
    field.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))
    await vi.waitFor(() => expect(row('Noodles')).not.toBeNull())
    const before = findRequests(app, 'GET', bookPath).length

    button('Add tags')!.click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(await findRequests(app, 'POST', `${bookPath}/tags/accepted`)[0]!.json()).toEqual({
      tags: [
        { label: 'Soup', recipeIds: [stew.id] },
        { label: 'Noodles', recipeIds: [penne.id] },
      ],
    })
    await vi.waitFor(() => expect(findRequests(app, 'GET', bookPath).length).toBe(before + 1))
    await vi.waitFor(() => expect(findRequests(app, 'GET', `${base}/recipes`).length).toBeGreaterThan(0))
    await vi.waitFor(() => expect(readToasts()).toEqual(['Tags added.']))
  })

  it('closes and says so while the recipe list has not been read again', async () => {
    let accepted = false
    const app = await open({
      [`POST ${bookPath}/tags/accepted`]: () => {
        accepted = true
        return new Response(null, { status: 204 })
      },
      [`GET ${base}/recipes`]: () => (accepted ? new Promise<Response>(() => {}) : Response.json(cookbook.recipes)),
    })
    await openSuggested(app)

    button('Add tags')!.click()

    await expectToast('Tags added.')
    await vi.waitFor(() => expect(findDialog()).toBeNull())
  })

  it('loads the cookbook again, closes the sheet and says so when someone else changed it', async () => {
    let reads = 0
    const app = await open({
      [`GET ${bookPath}`]: () => {
        if (++reads > 1) cookbook = { ...cookbook, recipes: [lentils, stew, gnocchi, tart] }
        return Response.json(cookbook)
      },
      [`POST ${bookPath}/tags/accepted`]: () => makeProblemResponse(409, 'cookbook-tags-mismatch', 'Those tags no longer fit the cookbook.'),
    })
    await openSuggested(app)

    button('Add tags')!.click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await expectToast('The cookbook changed. Ask again.')
  })

  it('keeps the sheet open with its ticks when the server refuses a label', async () => {
    const app = await open({ [`POST ${bookPath}/tags/accepted`]: () => makeProblemResponse(400, 'tag-name-invalid', 'A tag name is not valid: it is blank.') })
    await openSuggested(app)
    findRecipeTicks('Pasta')[0]!.click()
    await vi.waitFor(() => expect(summary()).toBe('2 tags go on 2 recipes.'))

    button('Add tags')!.click()

    await expectToast('A tag name is not valid')
    expect(summary()).toBe('2 tags go on 2 recipes.')
    expect(findRecipeTicks('Pasta').map(checked)).toEqual([false, true])
  })
})
