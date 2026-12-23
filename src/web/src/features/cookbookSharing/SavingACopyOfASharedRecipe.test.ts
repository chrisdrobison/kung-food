import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail } from '@/api'
import { clearOffline, readOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const bakeId = '44444444-0000-4000-8000-000000000001'
const copyId = '66666666-0000-4000-8000-000000000001'
const sharedPath = `/cookbooks/shared/${bakeId}/recipes/${soupId}`
const copyPath = `${base}/shared-cookbooks/${bakeId}/recipes/${soupId}/copy`
const words = { label: 'Save a copy', info: 'Adds this recipe to your own recipes, so you can edit it and plan meals with it. Later changes to this one do not change your copy.' }

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, (request: Request) => Response | Promise<Response>>

let role: 'Viewer' | 'Commenter' | 'Editor'
let apps: App[]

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
    Response.json({ id: bakeId, name: 'Sunday lunches', householdName: "Casey Cook's household", role, recipes: [], sections: [] }),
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

describe('saving a copy of a shared recipe', () => {
  it.each(['Viewer', 'Commenter', 'Editor'] as const)('offers Save a copy to a reader with the %s role', async (given) => {
    role = given
    const app = await open(sharedPath)
    await ready(app)

    expect(readText(copyButton(app))).toBe(words.label)
    expect(app.root.querySelector('[data-shared-recipe-edit]') !== null).toBe(given === 'Editor')
  })

  it('explains the copy behind an info button', async () => {
    const app = await open(sharedPath)
    await ready(app)

    app.root.querySelector<HTMLButtonElement>('[aria-label="About saving a copy"]')!.click()

    await vi.waitFor(() => expect(readText(document.body.querySelector('[data-info-content]'))).toBe(words.info))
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
