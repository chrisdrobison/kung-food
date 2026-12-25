import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail } from '@/api'
import { clearOffline, readOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { chooseFromMenu, findMenuButton } from '@/test/menus'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const bakeId = '44444444-0000-4000-8000-000000000001'
const copyId = '66666666-0000-4000-8000-000000000001'
const sharedPath = `/cookbooks/shared/${bakeId}/recipes/${soupId}`
const copyPath = `${base}/shared-cookbooks/${bakeId}/recipes/${soupId}/copy`
const bookPath = `/cookbooks/shared/${bakeId}`
const breadId = '55555555-0000-4000-8000-000000000001'
const saved = 'Lentil soup is in your recipes. It will not follow their later changes.'

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, (request: Request) => Response | Promise<Response>>

let role: 'Viewer' | 'Commenter' | 'Editor'
let savedAs: string | undefined
let apps: App[]

const makeListed = (id: string, title: string, copy?: string) => ({
  id,
  title,
  createdAt: '2026-12-01T10:00:00Z',
  tags: [] as string[],
  shared: { isNew: false, commentCount: 0, foodConflicts: [], savedAs: copy },
})

const makeCopied = (over: Partial<RecipeDetail> = {}): RecipeDetail => ({
  ...soup,
  id: copyId,
  provenance: { sourceUrl: 'https://example.com/lentil-soup', importId: null, method: 'JsonLd', importedAt: '2026-12-01T10:00:00Z', parserVersion: 1, kind: 'Url' },
  copiedFrom: { householdName: "Casey Cook's household", cookbookId: bakeId, recipeId: soupId, copiedAt: '2026-12-20T18:30:00Z' },
  ...over,
})

const makeRefusalResponse = (status: number, slug: string, detail: string) =>
  Response.json({ type: `urn:kungfood:problem:${slug}`, title: slug, status, detail }, { status, headers: { 'Content-Type': 'application/problem+json' } })

const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/cookbooks`]: () => Response.json([]),
  [`GET ${base}/recipes/tags`]: () => Response.json([]),
  [`GET ${base}/recipes`]: () => Response.json([]),
  [`GET ${base}/shared-cookbooks`]: () => Response.json([]),
  [`GET ${base}/shared-cookbooks/${bakeId}`]: () =>
    Response.json({
      id: bakeId,
      name: 'Sunday lunches',
      householdName: "Casey Cook's household",
      role,
      colour: 'Green',
      recipes: [makeListed(soupId, 'Lentil soup', savedAs), makeListed(breadId, 'Soda bread')],
      sections: [],
    }),
  [`GET ${base}/shared-cookbooks/${bakeId}/recipes/${soupId}`]: () => Response.json({ ...soup, provenance: undefined }),
  [`GET ${base}/recipes/${copyId}`]: () => Response.json(makeCopied()),
  ...extra,
})

async function open(path: string, extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(path, buildAnswerRoutes(extra), true)
  apps.push(app)
  return app
}

const copyButton = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-shared-recipe-copy]')!
const posts = (app: App) => app.requests.filter((r) => r.method === 'POST' && new URL(r.url).pathname === copyPath)
const ready = (app: App) => vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe-page]')).not.toBeNull())

beforeEach(async () => {
  role = 'Viewer'
  savedAs = undefined
  apps = []
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  for (const app of apps) {
    app.stop()
    app.unmount()
  }
  vi.useRealTimers()
  vi.restoreAllMocks()
  document.body.innerHTML = ''
})

describe('saving a copy of a shared recipe', () => {
  it.each(['Viewer', 'Commenter', 'Editor'] as const)('offers Save to your recipes to a reader with the %s role', async (given) => {
    role = given
    const app = await open(sharedPath)
    await ready(app)

    expect(readText(copyButton(app))).toBe('Save to your recipes')
  })

  it('says In your recipes when there is a copy, opens it, and keeps Save another copy behind the menu', async () => {
    savedAs = copyId
    const app = await open(sharedPath, { [`POST ${copyPath}`]: () => Response.json(makeCopied(), { status: 201 }) })
    await ready(app)

    expect(copyButton(app)).toBeNull()
    const link = app.root.querySelector<HTMLAnchorElement>('[data-shared-recipe-copied]')!
    expect(readText(link)).toBe('In your recipes')
    expect(link.getAttribute('href')).toBe(`/recipes/${copyId}`)
    await chooseFromMenu(findMenuButton(app.root, 'More for this recipe')!, 'Save another copy')

    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${copyId}`))
    expect(posts(app)).toHaveLength(1)
    await expectToast(saved)
  })

  it('goes to the copy, keeps it with where it came from, and makes the side bar count again', async () => {
    const app = await open(sharedPath, { [`POST ${copyPath}`]: () => Response.json(makeCopied(), { status: 201, headers: { Location: `${base}/recipes/${copyId}` } }) })
    await ready(app)
    const cookbookReads = () => app.requests.filter((r) => r.method === 'GET' && new URL(r.url).pathname === `${base}/cookbooks`).length
    const before = cookbookReads()

    copyButton(app).click()

    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${copyId}`))
    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-recipe-copied-from]'))).toBe("Copied from Casey Cook's household"))
    expect(posts(app)).toHaveLength(1)
    expect(cookbookReads()).toBeGreaterThan(before)
    await expectToast(saved)
    expect(((await readOffline<RecipeDetail>(`recipe:${householdId}:${copyId}`)) ?? null)?.copiedFrom?.householdName).toBe("Casey Cook's household")
  })

  it('is busy while it saves and ignores a second press', async () => {
    let finish: (response: Response) => void = () => {}
    const app = await open(sharedPath, { [`POST ${copyPath}`]: () => new Promise<Response>((resolve) => (finish = resolve)) })
    await ready(app)

    copyButton(app).click()
    await vi.waitFor(() => expect(posts(app)).toHaveLength(1))
    copyButton(app).click()
    copyButton(app).dispatchEvent(new MouseEvent('click', { bubbles: true }))
    await app.settle()

    expect(posts(app)).toHaveLength(1)
    expect(copyButton(app).disabled).toBe(true)
    finish(Response.json(makeCopied(), { status: 201 }))
    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${copyId}`))
    expect(posts(app)).toHaveLength(1)
  })

  it("shows the server's sentence under the button and stays on the page", async () => {
    const sentence = 'There is no such cookbook.'
    const app = await open(sharedPath, { [`POST ${copyPath}`]: () => makeRefusalResponse(404, 'no-such-cookbook', sentence) })
    await ready(app)

    copyButton(app).click()

    await expectToast(sentence)
    expect(app.where().path).toBe(sharedPath)
    expect(copyButton(app).disabled).toBe(false)
  })
})

describe('saving from a shared recipe while it takes long', () => {
  it('says the copy was saved and stays where the person has gone', async () => {
    let finish: (response: Response) => void = () => {}
    const app = await open(sharedPath, { [`POST ${copyPath}`]: () => new Promise<Response>((resolve) => (finish = resolve)) })
    await ready(app)
    copyButton(app).click()
    await vi.waitFor(() => expect(posts(app)).toHaveLength(1))
    await app.router.push('/cookbooks')
    await app.settle()

    finish(Response.json(makeCopied(), { status: 201 }))

    await expectToast(saved)
    await app.settle()
    expect(app.where().path).toBe('/cookbooks')
  })

  it('does not open the copy once the person has started for another page that has not loaded yet', async () => {
    let finish: (response: Response) => void = () => {}
    const app = await open(sharedPath, { [`POST ${copyPath}`]: () => new Promise<Response>((resolve) => (finish = resolve)) })
    await ready(app)
    app.router.beforeResolve((to) => (to.path === '/cookbooks' ? new Promise<boolean>(() => {}) : true))
    copyButton(app).click()
    await vi.waitFor(() => expect(posts(app)).toHaveLength(1))
    void app.router.push('/cookbooks')
    await app.settle()

    finish(Response.json(makeCopied(), { status: 201 }))

    await expectToast(saved)
    await app.settle()
    expect(app.where().path).toBe(sharedPath)
  })

  it('puts focus back on the menu when another copy cannot be made', async () => {
    savedAs = copyId
    const app = await open(sharedPath, {
      [`POST ${copyPath}`]: () => {
        // A browser drops the focus of a button that is switched off; jsdom does not.
        const elsewhere = document.body.appendChild(document.createElement('button'))
        elsewhere.focus()
        elsewhere.remove()
        return makeRefusalResponse(404, 'no-such-cookbook', 'There is no such cookbook.')
      },
    })
    await ready(app)

    await chooseFromMenu(findMenuButton(app.root, 'More for this recipe')!, 'Save another copy')

    await expectToast('There is no such cookbook.')
    await vi.waitFor(() => expect(document.activeElement).toBe(findMenuButton(app.root, 'More for this recipe')))
  })

  it('shows the menu as busy while another copy is made', async () => {
    savedAs = copyId
    const app = await open(sharedPath, { [`POST ${copyPath}`]: () => new Promise<Response>(() => {}) })
    await ready(app)

    await chooseFromMenu(findMenuButton(app.root, 'More for this recipe')!, 'Save another copy')

    await vi.waitFor(() => expect(posts(app)).toHaveLength(1))
    await vi.waitFor(() => expect(findMenuButton(app.root, 'More for this recipe')!.disabled).toBe(true))
  })
})

describe('saving from the list of a shared cookbook', () => {
  const save = (app: App) => app.root.querySelector<HTMLElement>(`[aria-label="Save Lentil soup to your recipes"]`)
  const findTick = (app: App) => app.root.querySelector<HTMLAnchorElement>(`[aria-label="Open your copy of Lentil soup"]`)
  const waitForList = (app: App) => vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2))

  it('makes one copy for two presses, stays, says so and turns into a tick that opens the copy and keeps focus', async () => {
    let finish: (response: Response) => void = () => {}
    const app = await open(bookPath, { [`POST ${copyPath}`]: () => new Promise<Response>((resolve) => (finish = resolve)) })
    await waitForList(app)

    save(app)!.focus()
    save(app)!.click()
    await vi.waitFor(() => expect(posts(app)).toHaveLength(1))
    save(app)!.click()
    save(app)!.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    await app.settle()
    finish(Response.json(makeCopied(), { status: 201 }))

    await vi.waitFor(() => expect(findTick(app)).not.toBeNull())
    expect(posts(app)).toHaveLength(1)
    expect(app.where().path).toBe(bookPath)
    expect(findTick(app)!.getAttribute('href')).toBe(`/recipes/${copyId}`)
    expect(save(app)).toBeNull()
    await vi.waitFor(() => expect(document.activeElement).toBe(findTick(app)))
    await expectToast(saved)
    expect(app.root.querySelector(`[aria-label="Save Soda bread to your recipes"]`)).not.toBeNull()
  })

  it('shows the tick from the start when the household has a copy', async () => {
    savedAs = copyId
    const app = await open(bookPath)
    await waitForList(app)

    expect(findTick(app)!.getAttribute('href')).toBe(`/recipes/${copyId}`)
    expect(save(app)).toBeNull()
  })

  it('ignores a press on a tick that has just taken the place of the +, then opens the copy', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    const app = await open(bookPath, { [`POST ${copyPath}`]: () => Response.json(makeCopied(), { status: 201 }) })
    await waitForList(app)
    save(app)!.click()
    await vi.waitFor(() => expect(findTick(app)).not.toBeNull())

    findTick(app)!.click()
    await app.settle()
    expect(app.where().path).toBe(bookPath)

    vi.setSystemTime(Date.now() + 601)
    findTick(app)!.click()
    await vi.waitFor(() => expect(app.where().path).toBe(`/recipes/${copyId}`))
  })

  it('gives + back and the reason when saving fails', async () => {
    const sentence = 'There is no such cookbook.'
    const app = await open(bookPath, { [`POST ${copyPath}`]: () => makeRefusalResponse(404, 'no-such-cookbook', sentence) })
    await waitForList(app)

    save(app)!.click()

    await expectToast(sentence)
    await vi.waitFor(() => expect((save(app) as HTMLButtonElement).disabled).toBe(false))
    expect(findTick(app)).toBeNull()
  })
})

describe('the line that says whose recipe a copy is', () => {
  it('names the household as a link to the shared recipe, after the web address line', async () => {
    const app = await open(`/recipes/${copyId}`)

    await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-copied-from]')).not.toBeNull())

    const line = app.root.querySelector('[data-recipe-copied-from]')!
    const link = line.querySelector<HTMLAnchorElement>('a')!
    expect(readText(line)).toBe("Copied from Casey Cook's household")
    expect(readText(link)).toBe("Casey Cook's household")
    expect(link.getAttribute('href')).toBe(sharedPath)
    const source = app.root.querySelector('[data-recipe-source]')!
    expect(readText(source)).toContain('Imported from example.com')
    expect(source.compareDocumentPosition(line) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('is not shown for an ordinary recipe, nor for one kept before copies existed', async () => {
    const app = await open(`/recipes/${copyId}`, { [`GET ${base}/recipes/${copyId}`]: () => Response.json(makeCopied({ copiedFrom: undefined })) })

    await vi.waitFor(() => expect(app.root.querySelector('h1')).not.toBeNull())

    expect(app.root.querySelector('[data-recipe-copied-from]')).toBeNull()
  })
})
