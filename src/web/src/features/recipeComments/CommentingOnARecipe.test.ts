import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { h } from 'vue'
import { api } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountApp } from '@/test/mountApp'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import RecipeConversations from './RecipeConversations.vue'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const bakeId = '44444444-0000-4000-8000-000000000001'
const holidaysId = '44444444-0000-4000-8000-000000000002'
const sharedComments = `${base}/shared-cookbooks/${bakeId}/recipes/${soupId}/comments`
const ownComments = `${base}/recipes/${soupId}/comments`
const ownBake = `${base}/cookbooks/${bakeId}/recipes/${soupId}/comments`

type Item = { id: string; text: string; writtenAt: string; canDelete: boolean; writerName?: string; householdName?: string }
type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, (request: Request) => Response | Promise<Response>>

let role: 'Viewer' | 'Commenter' | 'Editor'
let comments: Item[]
let conversations: { cookbookId: string; cookbookName: string; comments: Item[] }[]
let apps: App[]

const lovely: Item = { id: 'c1', text: 'Lovely.\nMore salt next time.', writtenAt: '2026-12-16T12:00:00Z', canDelete: false, writerName: 'Robin', householdName: 'The Nguyens' }
const mine: Item = { id: 'c2', text: 'Thanks!', writtenAt: '2026-12-17T12:00:00Z', canDelete: true, writerName: 'Casey', householdName: 'The Cooks' }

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
    Response.json({ id: bakeId, name: 'Sunday lunches', householdName: "Casey Cook's household", role, recipes: [] }),
  [`GET ${base}/shared-cookbooks/${bakeId}/recipes/${soupId}`]: () => Response.json({ ...soup, provenance: undefined }),
  [`GET ${sharedComments}`]: () => Response.json(comments),
  [`GET ${base}/recipes/${soupId}`]: () => Response.json(soup),
  [`GET ${base}/recipes/${soupId}/cookbooks`]: () => Response.json([]),
  [`GET ${ownComments}`]: () => Response.json(conversations),
  ...extra,
})

async function open(path: string, extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(path, buildAnswerRoutes(extra), true)
  apps.push(app)
  return app
}

const shared = (extra: Answers = {}) => open(`/cookbooks/shared/${bakeId}/recipes/${soupId}`, extra)
const own = (extra: Answers = {}) => open(`/recipes/${soupId}`, extra)

const section = (app: App) => app.root.querySelector<HTMLElement>('[data-shared-recipe-comments], [data-recipe-conversations]')
const field = (app: App) => app.root.querySelector<HTMLTextAreaElement>('[data-recipe-comment-composer] textarea')
const sendButton = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-recipe-comment-send]')!
const findAllListed = (app: App) => [...app.root.querySelectorAll('[data-recipe-comment]')]
const write = (area: HTMLTextAreaElement, value: string) => {
  area.value = value
  area.dispatchEvent(new Event('input', { bubbles: true }))
}
const sentTo = (app: App, method: string, path: string) => app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)

beforeEach(async () => {
  role = 'Commenter'
  comments = [lovely]
  conversations = []
  apps = []
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  apps.forEach((app) => app.unmount())
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('comments under a shared recipe', () => {
  it('lists them under a Comments heading, the writer in bold, then household and day, the text as written', async () => {
    const app = await shared()

    await vi.waitFor(() => expect(findAllListed(app)).toHaveLength(1))
    expect(readText(section(app)!.querySelector('h2'))).toBe('Comments')
    const one = findAllListed(app)[0]!
    expect(readText(one.querySelector('[data-recipe-comment-writer]'))).toBe('Robin')
    expect(readText(one.querySelector('[data-recipe-comment-when]'))).toBe('· The Nguyens · 16 December')
    expect(one.querySelector('[data-recipe-comment-text]')!.textContent).toBe('Lovely.\nMore salt next time.')
    expect(one.querySelector('[data-recipe-comment-delete]')).toBeNull()
  })

  it('shows a household that only reads the comments and no field, and no section at all when there are none', async () => {
    role = 'Viewer'
    const app = await shared()
    await vi.waitFor(() => expect(findAllListed(app)).toHaveLength(1))
    expect(field(app)).toBeNull()
    expect(app.root.querySelector('[data-recipe-comment-send]')).toBeNull()

    apps.pop()!.unmount()
    comments = []
    const empty = await shared()
    await vi.waitFor(() => expect(sentTo(empty, 'GET', sharedComments)).toHaveLength(1))
    await empty.settle()
    expect(section(empty)).toBeNull()
  })

  it('shows a field to a household that may comment, which sends the text, empties, adds the comment at the end and says so', async () => {
    const app = await shared({
      [`POST ${sharedComments}`]: async (request) => {
        const { text: sent } = (await request.json()) as { text: string }
        comments = [...comments, { ...mine, text: sent }]
        return Response.json(comments.at(-1), { status: 201 })
      },
    })
    await vi.waitFor(() => expect(field(app)).not.toBeNull())
    expect(sendButton(app).disabled).toBe(true)

    write(field(app)!, '  Made it <b>twice</b>.  ')
    await app.settle()
    sendButton(app).click()

    await vi.waitFor(() => expect(findAllListed(app)).toHaveLength(2))
    expect(sentTo(app, 'POST', sharedComments)).toHaveLength(1)
    expect(await sentTo(app, 'POST', sharedComments)[0]!.json()).toEqual({ text: '  Made it <b>twice</b>.  ' })
    const last = findAllListed(app).at(-1)!.querySelector('[data-recipe-comment-text]')!
    expect(last.textContent).toBe('  Made it <b>twice</b>.  ')
    expect(last.querySelector('b')).toBeNull()
    expect(field(app)!.value).toBe('')
    expect(readText(app.root.querySelector('[data-recipe-comments-announcement]'))).toBe('Comment added.')
  })

  it('keeps the text and says why when the server refuses it', async () => {
    const app = await shared({ [`POST ${sharedComments}`]: () => makeRefusalResponse(403, 'comments-not-allowed', 'Your household can read this cookbook, not comment on it.') })
    await vi.waitFor(() => expect(field(app)).not.toBeNull())

    write(field(app)!, 'Hello')
    await app.settle()
    sendButton(app).click()

    await expectToast('Your household can read this cookbook, not comment on it.')
    expect(field(app)!.value).toBe('Hello')
    expect(findAllListed(app)).toHaveLength(1)
  })

  it('says the comment is too long at the field and will not send it', async () => {
    const app = await shared()
    await vi.waitFor(() => expect(field(app)).not.toBeNull())

    write(field(app)!, 'a'.repeat(1001))
    await app.settle()

    expect(readText(app.root.querySelector('[data-recipe-comment-composer]'))).toContain('A comment can be up to 1000 characters.')
    expect(sendButton(app).disabled).toBe(true)
    write(field(app)!, 'a'.repeat(1000))
    await app.settle()
    expect(sendButton(app).disabled).toBe(false)
  })

  it('explains itself once, behind an info button', async () => {
    const app = await shared()
    await vi.waitFor(() => expect(field(app)).not.toBeNull())

    const info = app.root.querySelector<HTMLElement>('[data-recipe-comment-composer] [data-info]')!
    expect(info.getAttribute('aria-label')).toBe('About comments')
    info.click()
    await vi.waitFor(() => expect(readText(document.body.querySelector('[data-info-content]'))).toBe("Everyone who has this cookbook sees your comment, with your name and your household's name."))
  })

  it('asks before deleting a comment of the person, then removes it and says so', async () => {
    comments = [lovely, mine]
    const app = await shared({
      [`DELETE ${sharedComments}/c2`]: () => {
        comments = comments.filter((c) => c.id !== 'c2')
        return new Response(null, { status: 204 })
      },
    })
    await vi.waitFor(() => expect(findAllListed(app)).toHaveLength(2))
    expect(findAllListed(app)[0]!.querySelector('[data-recipe-comment-delete]')).toBeNull()

    findAllListed(app)[1]!.querySelector<HTMLElement>('[data-recipe-comment-delete]')!.click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(readText(findDialog())).toContain('Delete this comment?')
    expect(readText(findDialog())).toContain('It goes for everyone who has this cookbook.')
    expect(sentTo(app, 'DELETE', `${sharedComments}/c2`)).toHaveLength(0)
    ;[...findDialog()!.querySelectorAll('button')].find((b) => readText(b) === 'Delete')!.click()

    await vi.waitFor(() => expect(findAllListed(app)).toHaveLength(1))
    expect(sentTo(app, 'DELETE', `${sharedComments}/c2`)).toHaveLength(1)
    expect(readText(app.root.querySelector('[data-recipe-comments-announcement]'))).toBe('Comment deleted.')
  })

  it('puts focus on the next comment that can be deleted, and on the heading after the last one', async () => {
    comments = [mine, { ...mine, id: 'c4', text: 'Also this.' }]
    const app = await shared({
      [`DELETE ${sharedComments}/c2`]: () => new Response(null, { status: 204 }),
      [`DELETE ${sharedComments}/c4`]: () => new Response(null, { status: 204 }),
    })
    await vi.waitFor(() => expect(findAllListed(app)).toHaveLength(2))
    const deleteFirst = async () => {
      findAllListed(app)[0]!.querySelector<HTMLElement>('[data-recipe-comment-delete]')!.click()
      await vi.waitFor(() => expect(findDialog()).not.toBeNull())
      document.body.querySelector<HTMLElement>('[data-recipe-comment-confirm-delete]')!.click()
      await vi.waitFor(() => expect(findDialog()).toBeNull())
    }

    await deleteFirst()
    await vi.waitFor(() => expect(document.activeElement).toBe(findAllListed(app)[0]!.querySelector('[data-recipe-comment-delete]')))
    await deleteFirst()
    await vi.waitFor(() => expect(document.activeElement).toBe(section(app)!.querySelector('h2')))
  })

  it('does not delete when the question is cancelled', async () => {
    comments = [mine]
    const app = await shared()
    await vi.waitFor(() => expect(findAllListed(app)).toHaveLength(1))

    findAllListed(app)[0]!.querySelector<HTMLElement>('[data-recipe-comment-delete]')!.click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    ;[...findDialog()!.querySelectorAll('button')].find((b) => readText(b) === 'Cancel')!.click()
    await app.settle()

    expect(sentTo(app, 'DELETE', `${sharedComments}/c2`)).toHaveLength(0)
    expect(findAllListed(app)).toHaveLength(1)
  })

  it('says A former member when the writer is gone', async () => {
    comments = [{ id: 'c3', text: 'Hi', writtenAt: '2026-12-16T12:00:00Z', canDelete: false }]
    const app = await shared()

    await vi.waitFor(() => expect(findAllListed(app)).toHaveLength(1))
    expect(readText(findAllListed(app)[0]!.querySelector('[data-recipe-comment-writer]'))).toBe('A former member')
  })
})

describe('comments under the household’s own recipe', () => {
  it('renders nothing when no cookbook of the recipe is shared or has comments', async () => {
    const app = await own()
    await vi.waitFor(() => expect(sentTo(app, 'GET', ownComments)).toHaveLength(1))
    await app.settle()

    expect(app.root.querySelector('[data-recipe-conversations]')).toBeNull()
    expect(readText(app.root)).not.toContain('Comments')
  })

  it('renders nothing when the comments cannot be read', async () => {
    const app = await own({ [`GET ${ownComments}`]: () => makeRefusalResponse(500, 'oops', 'Broken.') })
    await vi.waitFor(() => expect(sentTo(app, 'GET', ownComments)).toHaveLength(1))
    await app.settle()

    expect(app.root.querySelector('[data-recipe-conversations]')).toBeNull()
  })

  it('shows one part for each cookbook under its name, with a field in each, and comments on the cookbook asked', async () => {
    conversations = [
      { cookbookId: holidaysId, cookbookName: 'Holidays', comments: [] },
      { cookbookId: bakeId, cookbookName: 'Sunday lunches', comments: [{ ...lovely, canDelete: true }] },
    ]
    const app = await own({
      [`POST ${ownBake}`]: () => Response.json({ ...mine, text: 'Thanks!' }, { status: 201 }),
    })

    await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-conversations]')).not.toBeNull())
    const parts = [...app.root.querySelectorAll('[data-recipe-conversation]')]
    expect(parts.map((p) => readText(p.querySelector('h3')))).toEqual(['Holidays', 'Sunday lunches'])
    expect(readText(app.root.querySelector('[data-recipe-conversations] h2'))).toBe('Comments')
    expect(parts[0]!.querySelectorAll('[data-recipe-comment]')).toHaveLength(0)
    expect(parts[1]!.querySelectorAll('[data-recipe-comment]')).toHaveLength(1)
    expect(parts.every((p) => p.querySelector('textarea') !== null)).toBe(true)

    write(parts[1]!.querySelector('textarea')!, 'Thanks!')
    await app.settle()
    parts[1]!.querySelector<HTMLButtonElement>('[data-recipe-comment-send]')!.click()

    await vi.waitFor(() => expect(sentTo(app, 'POST', ownBake)).toHaveLength(1))
    await vi.waitFor(() => expect(parts[1]!.querySelectorAll('[data-recipe-comment]')).toHaveLength(2))
    expect(parts[0]!.querySelectorAll('[data-recipe-comment]')).toHaveLength(0)
  })

  it('keeps what was typed when the connection goes and comes back', async () => {
    conversations = [{ cookbookId: bakeId, cookbookName: 'Sunday lunches', comments: [] }]
    const app = await own()
    await vi.waitFor(() => expect(field(app)).not.toBeNull())
    write(field(app)!, 'Half a thought')
    const onLine = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    window.dispatchEvent(new Event('offline'))
    await app.settle()
    onLine.mockReturnValue(true)
    window.dispatchEvent(new Event('online'))
    await app.settle()

    expect(field(app)!.value).toBe('Half a thought')
  })

  it('makes no request and shows nothing when the recipe page is offline', async () => {
    const asked: string[] = []
    api.setConfig({
      baseUrl: 'http://localhost',
      fetch: (async (input: Request) => {
        asked.push(new URL(input.url).pathname)
        return Response.json([{ cookbookId: bakeId, cookbookName: 'Sunday lunches', comments: [lovely] }])
      }) as unknown as typeof fetch,
    })
    setActivePinia(createPinia())
    const mounted = mountApp(() => h(RecipeConversations, { recipeId: soupId, offline: true }))
    apps.push(mounted as unknown as App)
    await flushPromises()

    expect(asked).toEqual([])
    expect(mounted.root.querySelector('[data-recipe-conversations]')).toBeNull()
  })
})
