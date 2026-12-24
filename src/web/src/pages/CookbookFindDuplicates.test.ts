import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, findEntryNamed, findMenuButton, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast, pressUndo } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, findRequests, readText } from '@/test/queries'
import { makeUsage } from '@/test/modelUsageFakes'

const bookId = '44444444-0000-4000-8000-000000000001'
const base = `/api/households/${householdId}`
const bookPath = `${base}/cookbooks/${bookId}`

const makeItem = (id: string, title: string, over: Record<string, unknown> = {}) => ({
  id,
  title,
  createdAt: '2026-03-03T10:00:00Z',
  tags: [] as string[],
  ...over,
})
const bananaA = makeItem('55555555-0000-4000-8000-00000000000a', 'Banana bread', { lastCookedOn: '2026-12-02' })
const bananaB = makeItem('55555555-0000-4000-8000-00000000000b', 'Easy Banana Bread')
const soup = makeItem('55555555-0000-4000-8000-00000000000c', 'Lentil soup')
const pieA = makeItem('55555555-0000-4000-8000-00000000000d', 'Apple pie')
const pieB = makeItem('55555555-0000-4000-8000-00000000000e', 'Apple pie too')
const pieC = makeItem('55555555-0000-4000-8000-00000000000f', 'Apple pie three')

let cookbook: { id: string; name: string; recipes: ReturnType<typeof makeItem>[]; sections: never[] }
let groups: { recipeIds: string[]; reasons: string[] }[]

function removeRecipeFromGroups(id: string) {
  groups = groups.map((group) => ({ ...group, recipeIds: group.recipeIds.filter((other) => other !== id) })).filter((group) => group.recipeIds.length > 1)
  return new Response(null, { status: 204 })
}

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/cookbooks`]: () => Response.json([]),
  [`GET ${base}/model-usage`]: () => Response.json(makeUsage()),
  [`GET ${bookPath}`]: () => Response.json(cookbook),
  [`GET ${bookPath}/duplicates`]: () => Response.json({ groups }),
  ...Object.fromEntries([bananaA, bananaB, pieA, pieB, pieC].map(({ id }) => [`DELETE ${bookPath}/recipes/${id}`, () => removeRecipeFromGroups(id)])),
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
const button = (label: string) => [...findDialog()!.querySelectorAll('button')].find((b) => readText(b) === label) as HTMLButtonElement | undefined
const removeButton = (title: string) => findDialog()!.querySelector<HTMLButtonElement>(`button[aria-label="Remove ${title} from cookbook"]`)!
const findAllGroupsShown = () => [...findDialog()!.querySelectorAll('[data-duplicate-group]')]

async function openSheet(app: App) {
  await chooseFromMenu(bookMenu(app), 'Find duplicates')
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
}

async function openFound(app: App) {
  await openSheet(app)
  await vi.waitFor(() => expect(findDialog()!.querySelector('[data-duplicates-summary]')).not.toBeNull())
}

beforeEach(async () => {
  cookbook = { id: bookId, name: 'Weeknights', recipes: [bananaA, soup, pieA, bananaB, pieB, pieC], sections: [] }
  groups = [
    { recipeIds: [bananaA.id, bananaB.id], reasons: ['MatchingNames'] },
    { recipeIds: [pieA.id, pieB.id, pieC.id], reasons: ['SameSource', 'SimilarContent'] },
  ]
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('Find duplicates in the cookbook menu', () => {
  it('is offered right before Change order, and without a model', async () => {
    const app = await open({ [`GET ${base}/model-usage`]: () => Response.json(makeUsage({ modelConfigured: false })) })

    await openMenu(bookMenu(app))

    const names = [...document.body.querySelectorAll('[role="menuitem"]')].map((e) => readText(e))
    expect(names).toContain('Find duplicates')
    expect(names.indexOf('Find duplicates')).toBe(names.indexOf('Change order') - 1)
    expect(findEntryNamed('Find duplicates')!.hasAttribute('data-duplicates-find')).toBe(true)
  })

  it('is not offered with fewer than two recipes', async () => {
    cookbook.recipes = [soup]
    const app = await open()

    await openMenu(bookMenu(app))

    expect(findEntryNamed('Edit cookbook')).toBeDefined()
    expect(findEntryNamed('Find duplicates')).toBeUndefined()
  })
})

describe('the find duplicates sheet', () => {
  it('asks as soon as it opens with a status, then says how many groups look alike and lists each with its reasons, recipes, dates and Remove', async () => {
    let answer: (response: Response) => void = () => {}
    const app = await open({ [`GET ${bookPath}/duplicates`]: () => new Promise<Response>((resolve) => (answer = resolve)) })

    await openSheet(app)

    expect(readText(findDialog()!.querySelector('h2'))).toBe('Find duplicates')
    expect(findDialog()!.querySelector('[role="status"]')!.textContent).toBe('Comparing the recipes…')
    answer(Response.json({ groups }))
    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-duplicates-summary]')).not.toBeNull())
    expect(findRequests(app, 'GET', `${bookPath}/duplicates`)).toHaveLength(1)
    expect(readText(findDialog()!.querySelector('[data-duplicates-summary]'))).toBe('2 groups of recipes look alike.')
    expect(findDialog()!.querySelector('[data-duplicates-summary]')!.getAttribute('role')).toBe('status')
    expect(readText(findDialog())).toContain('A recipe you remove here stays in your recipes.')
    expect(findAllGroupsShown().map((g) => readText(g.querySelector('[data-duplicate-reasons]')))).toEqual(['Matching names', 'Saved from the same page · Similar names and ingredients'])
    const first = findAllGroupsShown()[0]!
    const links = [...first.querySelectorAll('a')]
    expect(links.map((a) => readText(a))).toEqual(['Banana bread', 'Easy Banana Bread'])
    expect(links[0]!.getAttribute('href')).toBe(`/recipes/${bananaA.id}`)
    expect([...first.querySelectorAll('[data-duplicate-recipe] p')].map((p) => readText(p))).toEqual([
      'Added 3 March 2026 · Cooked 2 December 2026',
      'Added 3 March 2026 · Not cooked yet',
    ])
    expect(removeButton('Banana bread').textContent!.trim()).toBe('Remove')
    expect(readText(document.getElementById(removeButton('Banana bread').getAttribute('aria-describedby')!))).toBe('Added 3 March 2026 · Cooked 2 December 2026')
    expect(findAllGroupsShown()[1]!.querySelectorAll('[data-duplicate-remove]')).toHaveLength(3)
    expect(button('Done')).toBeDefined()
  })

  it('says one group in the singular', async () => {
    groups = [groups[0]!]
    const app = await open()

    await openFound(app)

    expect(readText(findDialog()!.querySelector('[data-duplicates-summary]'))).toBe('1 group of recipes looks alike.')
  })

  it('says so when no recipes look alike', async () => {
    groups = []
    const app = await open()
    await openSheet(app)

    await vi.waitFor(() => expect(readText(findDialog()!.querySelector('[data-duplicates-none]'))).toBe('No duplicates found.'))
    expect(findDialog()!.querySelector('[data-duplicates-summary]')).toBeNull()
  })

  it('shows a failure in an alert and asks again with Try again', async () => {
    let calls = 0
    const app = await open({
      [`GET ${bookPath}/duplicates`]: () => (++calls === 1 ? makeProblemResponse(500, 'server-error', 'Something went wrong.') : Response.json({ groups })),
    })
    await openSheet(app)

    await vi.waitFor(() => expect(readText(findDialog()!.querySelector('[role="alert"]'))).toContain('Something went wrong.'))
    button('Try again')!.click()

    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-duplicates-summary]')).not.toBeNull())
    expect(calls).toBe(2)
  })

  it('ignores an answer that arrives after it was closed or reopened', async () => {
    const waiting: ((response: Response) => void)[] = []
    const app = await open({ [`GET ${bookPath}/duplicates`]: () => new Promise<Response>((resolve) => waiting.push(resolve)) })
    await openSheet(app)
    await vi.waitFor(() => expect(waiting).toHaveLength(1))
    findDialog()!.querySelector<HTMLButtonElement>('button[aria-label]')!.click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())

    await openSheet(app)
    await vi.waitFor(() => expect(waiting).toHaveLength(2))
    waiting[0]!(Response.json({ groups: [{ recipeIds: [soup.id, pieA.id], reasons: ['SameSource'] }] }))
    await app.settle()
    expect(findDialog()!.querySelector('[data-duplicates-summary]')).toBeNull()
    waiting[1]!(Response.json({ groups }))

    await vi.waitFor(() => expect(findDialog()!.querySelector('[data-duplicates-summary]')).not.toBeNull())
    expect(findAllGroupsShown()).toHaveLength(2)
  })

  it('reads the cookbook again when the answer names a recipe the page does not have yet', async () => {
    const pho = makeItem('55555555-0000-4000-8000-000000000010', 'Pho')
    const app = await open()
    cookbook = { ...cookbook, recipes: [...cookbook.recipes, pho] }
    groups = [{ recipeIds: [soup.id, pho.id], reasons: ['SameSource'] }]

    await openFound(app)

    expect([...findDialog()!.querySelectorAll('a')].map((a) => readText(a))).toEqual(['Lentil soup', 'Pho'])
  })
})

describe('removing a recipe from the sheet', () => {
  it('takes it out of the cookbook, drops the row and a group left with one recipe, and moves focus to the next Remove button', async () => {
    const app = await open()
    await openFound(app)

    removeButton('Banana bread').click()

    await vi.waitFor(() => expect(findRequests(app, 'DELETE', `${bookPath}/recipes/${bananaA.id}`)).toHaveLength(1))
    await vi.waitFor(() => expect(findAllGroupsShown()).toHaveLength(1))
    expect(readText(findDialog()!.querySelector('[data-duplicates-summary]'))).toBe('1 group of recipes looks alike.')
    expect(findDialog()!.querySelector(`[data-duplicate-remove="${bananaB.id}"]`)).toBeNull()
    await vi.waitFor(() => expect(document.activeElement).toBe(removeButton('Apple pie')))
    expect(app.root.querySelectorAll('[data-cookbook-recipe]')).toHaveLength(5)
  })

  it('moves focus to the previous Remove button when the last one was removed', async () => {
    const app = await open()
    await openFound(app)

    removeButton('Apple pie three').click()

    await vi.waitFor(() => expect(findAllGroupsShown()[1]!.querySelectorAll('[data-duplicate-remove]')).toHaveLength(2))
    await vi.waitFor(() => expect(document.activeElement).toBe(removeButton('Apple pie too')))
  })

  it('says no duplicates are left when the last group goes, and focuses that message', async () => {
    groups = [groups[0]!]
    const app = await open()
    await openFound(app)

    removeButton('Easy Banana Bread').click()

    await vi.waitFor(() => expect(readText(findDialog()!.querySelector('[data-duplicates-none]'))).toBe('No duplicates left.'))
    await vi.waitFor(() => expect(document.activeElement).toBe(findDialog()!.querySelector('[data-duplicates-none]')))
  })

  it('loads the button and disables the others while it runs', async () => {
    let finish: (response: Response) => void = () => {}
    const app = await open({ [`DELETE ${bookPath}/recipes/${pieB.id}`]: () => new Promise<Response>((resolve) => (finish = resolve)) })
    await openFound(app)

    removeButton('Apple pie too').click()

    await vi.waitFor(() => expect(removeButton('Banana bread').disabled).toBe(true))
    expect(removeButton('Apple pie too').disabled).toBe(true)
    finish(new Response(null, { status: 204 }))
    await vi.waitFor(() => expect(removeButton('Banana bread').disabled).toBe(false))
  })

  it('shows a refusal in the sheet and keeps the row', async () => {
    const app = await open({ [`DELETE ${bookPath}/recipes/${bananaB.id}`]: () => makeProblemResponse(500, 'server-error', 'Something went wrong.') })
    await openFound(app)

    removeButton('Easy Banana Bread').click()

    await expectToast('Something went wrong.')
    expect(findAllGroupsShown()).toHaveLength(2)
    expect(removeButton('Easy Banana Bread').disabled).toBe(false)
  })

  it('compares again after a removal, so recipes alike only through the removed one leave and the reasons are true', async () => {
    const app = await open()
    await openFound(app)
    groups = [groups[0]!]

    removeButton('Apple pie too').click()

    await vi.waitFor(() => expect(findAllGroupsShown()).toHaveLength(1))
    expect(findDialog()!.querySelector(`[data-duplicate-remove="${pieA.id}"]`)).toBeNull()
    expect(findRequests(app, 'GET', `${bookPath}/duplicates`)).toHaveLength(2)
    await vi.waitFor(() => expect(document.activeElement).toBe(removeButton('Easy Banana Bread')))
  })

  it('only drops the removed row when comparing again fails', async () => {
    let calls = 0
    const app = await open({
      [`GET ${bookPath}/duplicates`]: () => (++calls === 1 ? Response.json({ groups }) : makeProblemResponse(500, 'server-error', 'Something went wrong.')),
    })
    await openFound(app)

    removeButton('Apple pie too').click()

    await vi.waitFor(() => expect(findAllGroupsShown()[1]!.querySelectorAll('[data-duplicate-remove]')).toHaveLength(2))
    expect(findDialog()!.querySelector('[role="alert"]')).toBeNull()
  })

  it('closes with Done', async () => {
    const app = await open()
    await openFound(app)

    button('Done')!.click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
  })
})

describe('They are different', () => {
  const differentPath = `${bookPath}/duplicates/different`
  const bananas = () => [bananaA.id, bananaB.id]
  const markButton = (title: string) => findDialog()!.querySelector<HTMLButtonElement>(`button[aria-label="They are different: ${title}"]`)!

  async function sendDifferent(request: Request) {
    const sent = (await request.json()) as { recipeIds: string[]; different: boolean }
    groups = sent.different
      ? groups.filter((group) => group.recipeIds[0] !== sent.recipeIds[0])
      : [{ recipeIds: sent.recipeIds, reasons: ['MatchingNames'] }, ...groups]
    return new Response(null, { status: 204 })
  }

  it('remembers the group, says so, drops it and moves focus to the next group', async () => {
    const app = await open({ [`PUT ${differentPath}`]: sendDifferent })
    await openFound(app)

    markButton('Banana bread, Easy Banana Bread').click()

    await vi.waitFor(() => expect(findAllGroupsShown()).toHaveLength(1))
    expect(await findRequests(app, 'PUT', differentPath)[0]!.json()).toEqual({ recipeIds: bananas(), different: true })
    await expectToast('Remembered as different.')
    expect(findRequests(app, 'GET', `${bookPath}/duplicates`)).toHaveLength(2)
    await vi.waitFor(() => expect(document.activeElement).toBe(findAllGroupsShown()[0]!.querySelector('a')))
  })

  it('forgets it on Undo and compares again', async () => {
    const app = await open({ [`PUT ${differentPath}`]: sendDifferent })
    await openFound(app)
    markButton('Banana bread, Easy Banana Bread').click()
    await vi.waitFor(() => expect(findAllGroupsShown()).toHaveLength(1))

    await pressUndo()

    await vi.waitFor(() => expect(findAllGroupsShown()).toHaveLength(2))
    expect(await findRequests(app, 'PUT', differentPath)[1]!.json()).toEqual({ recipeIds: bananas(), different: false })
  })

  it('says the cookbook changed and compares again when the server says so', async () => {
    const app = await open({ [`PUT ${differentPath}`]: () => makeProblemResponse(409, 'cookbook-duplicates-mismatch', 'Those no longer fit.') })
    await openFound(app)

    markButton('Banana bread, Easy Banana Bread').click()

    await expectToast('The cookbook changed, so the recipes were compared again.')
    await vi.waitFor(() => expect(findRequests(app, 'GET', `${bookPath}/duplicates`)).toHaveLength(2))
    expect(findAllGroupsShown()).toHaveLength(2)
  })

  it('has no button on a group of more than 50', async () => {
    const many = Array.from({ length: 51 }, (_, at) => makeItem(`55555555-0000-4000-8000-${String(at + 100).padStart(12, '0')}`, `Stew ${at}`))
    cookbook = { ...cookbook, recipes: many }
    groups = [{ recipeIds: many.map((recipe) => recipe.id), reasons: ['MatchingNames'] }]
    const app = await open()

    await openFound(app)

    expect(findDialog()!.querySelector('[data-duplicate-different]')).toBeNull()
  })
})
