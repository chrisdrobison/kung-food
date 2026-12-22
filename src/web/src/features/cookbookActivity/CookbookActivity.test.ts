import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { chooseFromMenu, findMenuButton } from '@/test/menus'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'
import { findDialog, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const ownId = '44444444-0000-4000-8000-000000000001'
const aloneId = '44444444-0000-4000-8000-000000000002'
const sharedId = '44444444-0000-4000-8000-000000000003'
const pieId = '55555555-0000-4000-8000-000000000001'
const breadId = '55555555-0000-4000-8000-000000000002'

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
type App = Awaited<ReturnType<typeof mountRoutedApp>>

const makeItem = (id: string, title: string) => ({ id, title, createdAt: '2026-12-01T10:00:00Z', tags: [] as string[] })
const makeEntry = (kind: string, at: string, extra: object = {}) => ({
  kind,
  recipeId: pieId,
  recipeTitle: 'Leek pie',
  at,
  isNew: false,
  personName: 'Ana',
  householdName: 'The Smiths',
  ...extra,
})

let counts: { cookbookId: string; newCount: number }[]
let entries: ReturnType<typeof makeEntry>[]
let marks: unknown[]
let failReads: boolean
let apps: App[]

const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes`]: () => Response.json([makeItem(pieId, 'Leek pie')]),
  [`GET ${base}/recipes/tags`]: () => Response.json([]),
  [`GET ${base}/cookbooks`]: () =>
    Response.json([
      { id: ownId, name: 'Weeknights', description: null, recipeCount: 1 },
      { id: aloneId, name: 'Just ours', description: null, recipeCount: 1 },
    ]),
  [`GET ${base}/cookbooks/${ownId}`]: () => Response.json({ id: ownId, name: 'Weeknights', description: null, recipes: [makeItem(pieId, 'Leek pie'), makeItem(breadId, 'Soda bread')], sections: [] }),
  [`GET ${base}/cookbooks/${aloneId}`]: () => Response.json({ id: aloneId, name: 'Just ours', description: null, recipes: [makeItem(pieId, 'Leek pie')], sections: [] }),
  [`GET ${base}/shared-cookbooks`]: () => Response.json([{ id: sharedId, name: 'Sunday lunches', recipeCount: 1, householdName: 'The Nguyens' }]),
  [`GET ${base}/shared-cookbooks/${sharedId}`]: () =>
    Response.json({ id: sharedId, name: 'Sunday lunches', description: null, householdName: 'The Nguyens', role: 'Viewer', recipes: [makeItem(pieId, 'Leek pie')], sections: [] }),
  [`GET ${base}/cookbook-activity`]: () => (failReads ? Response.json({ title: 'Down', status: 500 }, { status: 500 }) : Response.json(counts)),
  [`GET ${base}/cookbook-activity/${sharedId}`]: () => Response.json({ entries }),
  [`GET ${base}/cookbook-activity/${ownId}`]: () => Response.json({ entries }),
  [`PUT ${base}/cookbook-activity/${sharedId}/seen`]: async (request) => {
    marks.push(await request.json())
    return new Response(null, { status: 204 })
  },
  ...extra,
})

async function open(path: string, width = 1360, extra: Answers = {}) {
  stubViewport(width)
  stubContainerWidth(width - 240)
  const app = await mountRoutedApp(path, buildAnswerRoutes(extra), true)
  apps.push(app)
  return app
}

const requestsTo = (app: App, path: string) => app.requests.filter((r) => new URL(r.url).pathname === path).length
const opener = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-activity-open]')

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  counts = [
    { cookbookId: ownId, newCount: 2 },
    { cookbookId: sharedId, newCount: 1 },
  ]
  entries = [
    makeEntry('Commented', '2026-12-16T10:00:00Z', { isNew: true, comment: 'Needs more salt.' }),
    makeEntry('Changed', '2026-12-15T10:00:00Z', { isNew: true, personName: undefined }),
    makeEntry('Added', '2026-12-14T10:00:00Z', { householdName: undefined }),
  ]
  marks = []
  failReads = false
  apps = []
})

afterEach(() => {
  apps.forEach((app) => {
    app.unmount()
    app.stop()
  })
  document.body.innerHTML = ''
  vi.unstubAllGlobals()
})

describe('what is new in cookbooks', () => {
  it('shows the total on Cookbooks in the side bar with a name that says how many', async () => {
    const app = await open('/recipes')
    await vi.waitFor(() => expect(app.root.querySelector('nav a[aria-label="Cookbooks, 3 new"]')).not.toBeNull())
    expect(readText(app.root.querySelector('nav a[aria-label="Cookbooks, 3 new"] [data-nav-badge]'))).toBe('3')
  })

  it('shows the total on Recipes in the phone bar, which leads to the cookbooks', async () => {
    const app = await open('/recipes', 375)
    await vi.waitFor(() => expect(app.root.querySelector('nav a[aria-label="Recipes, 3 new in cookbooks"]')).not.toBeNull())
  })

  it('puts a line above the recipe list on a phone that leads to the cookbooks', async () => {
    const app = await open('/recipes', 375)
    await vi.waitFor(() => expect(app.root.querySelector('[data-new-in-cookbooks]')).not.toBeNull())
    const line = app.root.querySelector<HTMLAnchorElement>('[data-new-in-cookbooks]')!
    expect(readText(line)).toBe('3 new in shared cookbooks')
    expect(line.getAttribute('href')).toBe('/cookbooks')
  })

  it('has no such line on a wide screen, and none when nothing is new', async () => {
    const wide = await open('/recipes')
    await vi.waitFor(() => expect(wide.root.querySelector('nav a[aria-label="Cookbooks, 3 new"]')).not.toBeNull())
    expect(wide.root.querySelector('[data-new-in-cookbooks]')).toBeNull()

    counts = [{ cookbookId: ownId, newCount: 0 }]
    const phone = await open('/recipes', 375)
    await vi.waitFor(() => expect(requestsTo(phone, `${base}/cookbook-activity`)).toBeGreaterThan(0))
    await phone.settle()
    expect(phone.root.querySelector('[data-new-in-cookbooks]')).toBeNull()
    expect(phone.root.querySelector('[data-nav-badge]')).toBeNull()
  })

  it('says how many are new on the tile of each cookbook that has any, own and shared', async () => {
    const app = await open('/cookbooks')
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-cookbook] [data-cookbook-row-new]')).not.toBeNull())
    const own = [...app.root.querySelectorAll('[data-cookbook-row]')].map((row) => readText(row.querySelector('[data-cookbook-row-new]')))
    expect(own).toEqual(['2 new', undefined])
    expect(readText(app.root.querySelector('[data-shared-cookbook] [data-cookbook-row-new]'))).toBe('1 new')
  })

  it('reads again when the page is shown again, when the connection returns and when a cookbook page is entered', async () => {
    const app = await open('/recipes')
    const url = `${base}/cookbook-activity`
    await vi.waitFor(() => expect(requestsTo(app, url)).toBe(1))

    vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden')
    document.dispatchEvent(new Event('visibilitychange'))
    await app.settle()
    expect(requestsTo(app, url)).toBe(1)
    vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('visible')
    document.dispatchEvent(new Event('visibilitychange'))
    await vi.waitFor(() => expect(requestsTo(app, url)).toBe(2))

    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(requestsTo(app, url)).toBe(3))

    await app.router.push('/cookbooks')
    await vi.waitFor(() => expect(requestsTo(app, url)).toBe(4))
    await app.router.push(`/cookbooks/${ownId}`)
    await vi.waitFor(() => expect(requestsTo(app, url)).toBe(5))
  })

  it('keeps what it had when a read fails, and says nothing', async () => {
    const app = await open('/recipes')
    await vi.waitFor(() => expect(app.root.querySelector('nav a[aria-label="Cookbooks, 3 new"]')).not.toBeNull())

    failReads = true
    const before = requestsTo(app, `${base}/cookbook-activity`)
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(requestsTo(app, `${base}/cookbook-activity`)).toBe(before + 1))
    await app.settle()
    expect(app.root.querySelector('nav a[aria-label="Cookbooks, 3 new"]')).not.toBeNull()
    expect(app.root.querySelector('[role="alert"]')).toBeNull()
  })
})

describe('the activity of a cookbook', () => {
  it('has a button on a shared cookbook, with how many are new beside it', async () => {
    const app = await open(`/cookbooks/shared/${sharedId}`)
    await vi.waitFor(() => expect(readText(opener(app))).toBe('Activity 1 new'))
  })

  it('has a button on an own cookbook only while it is among the counts', async () => {
    const shared = await open(`/cookbooks/${ownId}`)
    await vi.waitFor(() => expect(readText(opener(shared))).toBe('Activity 2 new'))

    const alone = await open(`/cookbooks/${aloneId}`)
    await vi.waitFor(() => expect(requestsTo(alone, `${base}/cookbook-activity`)).toBeGreaterThan(0))
    await alone.settle()
    expect(opener(alone)).toBeNull()
  })

  it('has no button while the order is changed', async () => {
    const app = await open(`/cookbooks/${ownId}`)
    await vi.waitFor(() => expect(opener(app)).not.toBeNull())
    await chooseFromMenu(findMenuButton(app.root, 'More for this cookbook')!, 'Change order')
    await vi.waitFor(() => expect(app.root.querySelector('[data-order-done]')).not.toBeNull())
    expect(opener(app)).toBeNull()
  })

  it('lists who did what, from which household and when, marks the new ones, and clamps a long comment', async () => {
    const app = await open(`/cookbooks/shared/${sharedId}`)
    await vi.waitFor(() => expect(opener(app)).not.toBeNull())
    opener(app)!.click()
    await vi.waitFor(() => expect(findDialog()?.querySelectorAll('[data-activity-entry]').length).toBe(3))

    const rows = [...findDialog()!.querySelectorAll('[data-activity-entry]')]
    expect(rows.map((r) => [...r.querySelectorAll('p')].map((p) => readText(p)).join(' | '))).toEqual([
      'Ana commented on Leek pie New | The Smiths · 16 December | Needs more salt.',
      'A former member changed Leek pie New | The Smiths · 15 December',
      'Ana added Leek pie | 14 December',
    ])
    expect(rows[0]!.querySelector('b')?.textContent).toBe('Ana')
    expect(rows[0]!.querySelector('[data-activity-comment]')?.className).toContain('line-clamp-2')
    expect(rows[2]!.querySelector('[data-activity-is-new]')).toBeNull()
    expect(rows[0]!.querySelector('a')?.getAttribute('href')).toBe(`/cookbooks/shared/${sharedId}/recipes/${pieId}`)
  })

  it('marks the activity seen through the newest entry as given, and the count goes to nothing while the entries keep New', async () => {
    const app = await open(`/cookbooks/shared/${sharedId}`)
    await vi.waitFor(() => expect(readText(opener(app))).toBe('Activity 1 new'))
    opener(app)!.click()
    await vi.waitFor(() => expect(marks).toEqual([{ through: '2026-12-16T10:00:00Z' }]))

    await vi.waitFor(() => expect(readText(opener(app))).toBe('Activity'))
    expect(findDialog()!.querySelectorAll('[data-activity-is-new]').length).toBe(2)
    expect(app.root.querySelector('nav a[aria-label="Cookbooks, 2 new"]')).not.toBeNull()
  })

  it('says there is nothing yet, and sends no mark', async () => {
    entries = []
    const app = await open(`/cookbooks/shared/${sharedId}`)
    await vi.waitFor(() => expect(opener(app)).not.toBeNull())
    opener(app)!.click()
    await vi.waitFor(() => expect(readText(findDialog()?.querySelector('[data-activity-empty]'))).toBe('Nothing yet.'))
    expect(marks).toEqual([])
  })

  it('offers to try again when it cannot be read', async () => {
    let failing = true
    const app = await open(`/cookbooks/shared/${sharedId}`, 1360, {
      [`GET ${base}/cookbook-activity/${sharedId}`]: () => (failing ? Response.json({ title: 'Down', status: 500 }, { status: 500 }) : Response.json({ entries })),
    })
    await vi.waitFor(() => expect(opener(app)).not.toBeNull())
    opener(app)!.click()
    await vi.waitFor(() => expect(findDialog()?.querySelector('[data-activity-failed]')).toBeTruthy())

    failing = false
    ;[...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.includes('Try again'))!.click()
    await vi.waitFor(() => expect(findDialog()?.querySelectorAll('[data-activity-entry]').length).toBe(3))
  })

  it('leaves the count alone when marking fails', async () => {
    const app = await open(`/cookbooks/shared/${sharedId}`, 1360, {
      [`PUT ${base}/cookbook-activity/${sharedId}/seen`]: () => Response.json({ title: 'Down', status: 500 }, { status: 500 }),
    })
    await vi.waitFor(() => expect(opener(app)).not.toBeNull())
    opener(app)!.click()
    await vi.waitFor(() => expect(findDialog()?.querySelectorAll('[data-activity-entry]').length).toBe(3))
    await app.settle()
    expect(readText(opener(app))).toBe('Activity 1 new')
  })

  it('closes the sheet when a recipe link is followed', async () => {
    const app = await open(`/cookbooks/shared/${sharedId}`)
    await vi.waitFor(() => expect(opener(app)).not.toBeNull())
    opener(app)!.click()
    await vi.waitFor(() => expect(findDialog()?.querySelector('[data-activity-entry] a')).toBeTruthy())
    findDialog()!.querySelector<HTMLAnchorElement>('[data-activity-entry] a')!.click()
    await vi.waitFor(() => expect(app.where().path).toBe(`/cookbooks/shared/${sharedId}/recipes/${pieId}`))
    await vi.waitFor(() => expect(findDialog()).toBeNull())
  })
})
