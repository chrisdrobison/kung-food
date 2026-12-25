import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { chooseFromMenu, findMenuButton } from '@/test/menus'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'
import { findDialog, readText } from '@/test/queries'
import { makeCookbookItem } from '@/test/cookbookFakes'

const base = `/api/households/${householdId}`
const ownId = '44444444-0000-4000-8000-000000000001'
const aloneId = '44444444-0000-4000-8000-000000000002'
const sharedId = '44444444-0000-4000-8000-000000000003'
const pieId = '55555555-0000-4000-8000-000000000001'
const breadId = '55555555-0000-4000-8000-000000000002'

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
type App = Awaited<ReturnType<typeof mountRoutedApp>>

// Local times, so the days read the same in every time zone.
const buildTime = (day: number, hour = 10) => new Date(2026, 11, day, hour).toISOString()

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
let viewport: ReturnType<typeof stubViewport>

const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes`]: () => Response.json([makeCookbookItem(pieId, 'Leek pie')]),
  [`GET ${base}/recipes/tags`]: () => Response.json([]),
  [`GET ${base}/cookbooks`]: () =>
    Response.json([
      { id: ownId, name: 'Weeknights', description: null, recipeCount: 1 },
      { id: aloneId, name: 'Just ours', description: null, recipeCount: 1 },
    ]),
  [`GET ${base}/cookbooks/${ownId}`]: () => Response.json({ id: ownId, name: 'Weeknights', description: null, recipes: [makeCookbookItem(pieId, 'Leek pie'), makeCookbookItem(breadId, 'Soda bread')], sections: [] }),
  [`GET ${base}/cookbooks/${aloneId}`]: () => Response.json({ id: aloneId, name: 'Just ours', description: null, recipes: [makeCookbookItem(pieId, 'Leek pie')], sections: [] }),
  [`GET ${base}/shared-cookbooks`]: () => Response.json([{ id: sharedId, name: 'Sunday lunches', recipeCount: 1, householdName: 'The Nguyens' }]),
  [`GET ${base}/shared-cookbooks/${sharedId}`]: () =>
    Response.json({ id: sharedId, name: 'Sunday lunches', description: null, householdName: 'The Nguyens', role: 'Viewer', recipes: [makeCookbookItem(pieId, 'Leek pie')], sections: [] }),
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
  viewport = stubViewport(width)
  stubContainerWidth(width - 240)
  const app = await mountRoutedApp(path, buildAnswerRoutes(extra), true)
  apps.push(app)
  return app
}

const requestsTo = (app: App, path: string) => app.requests.filter((r) => new URL(r.url).pathname === path).length
const opener = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-activity-open]')

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(buildTime(17, 12))
  localStorage.clear()
  await clearOffline()
  counts = [
    { cookbookId: ownId, newCount: 2 },
    { cookbookId: sharedId, newCount: 1 },
  ]
  entries = [
    makeEntry('Commented', buildTime(16), { isNew: true, comment: 'Needs more salt.' }),
    makeEntry('Changed', buildTime(15), { isNew: true, personName: undefined }),
    makeEntry('Added', buildTime(14), { householdName: undefined }),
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
  vi.useRealTimers()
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

describe('what’s new in one cookbook', () => {
  it('has a button on a shared cookbook, with how many are new beside it', async () => {
    const app = await open(`/cookbooks/shared/${sharedId}`)
    await vi.waitFor(() => expect(opener(app)?.getAttribute('aria-label')).toBe("What's new, 1 new"))
    expect(readText(opener(app)!.querySelector('[data-activity-new-count]'))).toBe('1')
    expect(readText(opener(app))).toContain("What's new")
  })

  it('has a button on an own cookbook only while it is among the counts', async () => {
    const shared = await open(`/cookbooks/${ownId}`)
    await vi.waitFor(() => expect(opener(shared)?.getAttribute('aria-label')).toBe("What's new, 2 new"))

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

    expect(readText(findDialog()!.querySelector('h2'))).toBe("What's new")
    const rows = [...findDialog()!.querySelectorAll('[data-activity-entry]')]
    expect(rows.map((r) => [...r.querySelectorAll('p')].map((p) => readText(p)).join(' | '))).toEqual([
      'Ana commented on Leek pie | Needs more salt. | The Smiths · Yesterday · New',
      'A former member changed Leek pie | The Smiths · Tuesday · New',
      'Ana added Leek pie | Monday',
    ])
    expect(rows[0]!.querySelector('b')?.textContent).toBe('Ana')
    expect(rows[0]!.querySelector('[data-activity-comment]')?.className).toContain('line-clamp-2')
    expect(rows[2]!.querySelector('[data-activity-is-new]')).toBeNull()
    expect(rows[0]!.querySelector('a')?.getAttribute('href')).toBe(`/cookbooks/shared/${sharedId}/recipes/${pieId}?comments`)
    expect(rows[1]!.querySelector('a')?.getAttribute('href')).toBe(`/cookbooks/shared/${sharedId}/recipes/${pieId}`)
  })

  it('links a comment in the household’s own cookbook to the recipe alone', async () => {
    const app = await open(`/cookbooks/${ownId}`)
    await vi.waitFor(() => expect(opener(app)).not.toBeNull())
    opener(app)!.click()
    await vi.waitFor(() => expect(findDialog()?.querySelectorAll('[data-activity-entry]').length).toBe(3))

    expect(findDialog()!.querySelector('[data-activity-entry] a')?.getAttribute('href')).toBe(`/recipes/${pieId}`)
  })

  it('marks the activity seen through the newest entry as given, and the count goes to nothing while the entries keep New', async () => {
    const app = await open(`/cookbooks/shared/${sharedId}`)
    await vi.waitFor(() => expect(opener(app)?.getAttribute('aria-label')).toBe("What's new, 1 new"))
    opener(app)!.click()
    await vi.waitFor(() => expect(marks).toEqual([{ through: buildTime(16) }]))

    await vi.waitFor(() => expect(opener(app)?.getAttribute('aria-label')).toBe("What's new"))
    expect(opener(app)!.querySelector('[data-activity-new-count]')).toBeNull()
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
    expect(opener(app)?.getAttribute('aria-label')).toBe("What's new, 1 new")
  })

  it('opens a comment’s recipe with its comments, and closes the panel behind it', async () => {
    const app = await open(`/cookbooks/shared/${sharedId}`, 1360, {
      [`GET ${base}/shared-cookbooks/${sharedId}/recipes/${pieId}`]: () => Response.json({ ...soup, id: pieId }),
      [`GET ${base}/shared-cookbooks/${sharedId}/recipes/${pieId}/comments`]: () =>
        Response.json([{ id: 'c1', text: 'Needs more salt.', writtenAt: buildTime(16), canDelete: false, writerName: 'Ana' }]),
    })
    await vi.waitFor(() => expect(opener(app)).not.toBeNull())
    opener(app)!.click()
    await vi.waitFor(() => expect(findDialog()?.querySelector('[data-activity-entry] a')).toBeTruthy())
    findDialog()!.querySelector<HTMLAnchorElement>('[data-activity-entry] a')!.click()

    await vi.waitFor(() => expect(app.where().path).toBe(`/cookbooks/shared/${sharedId}/recipes/${pieId}`))
    await vi.waitFor(() => expect(document.body.querySelector('[data-recipe-comments-panel] [data-recipe-comment]')).not.toBeNull())
    expect(document.body.querySelector('[data-activity-sheet]')).toBeNull()
  })
})

describe('what’s new on the household’s own cookbook', () => {
  it('is one side panel with the others: the recipe’s closes for it, and the other way round', async () => {
    const app = await open(`/cookbooks/${ownId}`)
    await vi.waitFor(() => expect(opener(app)).not.toBeNull())
    const openRecipePanel = async () => {
      app.root.querySelector<HTMLButtonElement>('[data-recipe-menu]')!.click()
      await vi.waitFor(() => expect(document.body.querySelector('[data-recipe-panel]')).not.toBeNull())
    }
    await openRecipePanel()

    opener(app)!.click()
    await vi.waitFor(() => expect(document.body.querySelector('[data-activity-sheet]')).not.toBeNull())
    await vi.waitFor(() => expect(document.body.querySelector('[data-recipe-panel]')).toBeNull())
    await vi.waitFor(() => expect(document.body.querySelectorAll('[data-activity-entry]')).toHaveLength(3))

    await openRecipePanel()
    await vi.waitFor(() => expect(document.body.querySelector('[data-activity-sheet]')).toBeNull())
  })
})

describe('the what’s new panel', () => {
  const close = () => findDialog()!.querySelector<HTMLButtonElement>('button[aria-label="Close"]')!.click()
  const findNewMarks = () => findDialog()!.querySelectorAll('[data-activity-is-new]')

  async function openNews(app: App) {
    await vi.waitFor(() => expect(opener(app)).not.toBeNull())
    opener(app)!.focus()
    opener(app)!.click()
    await vi.waitFor(() => expect(findDialog()?.querySelector('[data-activity-sheet]')).toBeTruthy())
  }

  it.each([`/cookbooks/shared/${sharedId}`, `/cookbooks/${ownId}`])('stays as it was when the window crosses to the other header, on %s', async (path) => {
    const id = path.split('/').at(-1)!
    const app = await open(path, 1100, { [`PUT ${base}/cookbook-activity/${id}/seen`]: () => new Response(null, { status: 204 }) })
    await openNews(app)
    await vi.waitFor(() => expect(findNewMarks()).toHaveLength(2))

    viewport.resize(900)
    await app.settle()

    expect(findNewMarks()).toHaveLength(2)
    expect(requestsTo(app, `${base}/cookbook-activity/${id}`)).toBe(1)
    close()
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(opener(app)))
  })

  it('marks nothing seen when it is closed before the entries arrive', async () => {
    let finish: () => void = () => {}
    const app = await open(`/cookbooks/shared/${sharedId}`, 1360, {
      [`GET ${base}/cookbook-activity/${sharedId}`]: () => new Promise<Response>((resolve) => (finish = () => resolve(Response.json({ entries })))),
    })
    await openNews(app)
    close()
    await vi.waitFor(() => expect(findDialog()).toBeNull())

    finish()
    await app.settle()
    await app.settle()

    expect(marks).toEqual([])
  })

  it('keeps a newer list of entries when an older one arrives after it', async () => {
    let reads = 0
    let finish: () => void = () => {}
    const app = await open(`/cookbooks/shared/${sharedId}`, 1360, {
      [`GET ${base}/cookbook-activity/${sharedId}`]: () => {
        reads += 1
        if (reads > 1) return Response.json({ entries })
        return new Promise<Response>((resolve) => (finish = () => resolve(Response.json({ entries: entries.slice(0, 1) }))))
      },
    })
    await openNews(app)
    close()
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    await openNews(app)
    await vi.waitFor(() => expect(findDialog()!.querySelectorAll('[data-activity-entry]')).toHaveLength(3))

    finish()
    await app.settle()
    await app.settle()

    expect(findDialog()!.querySelectorAll('[data-activity-entry]')).toHaveLength(3)
  })
})
