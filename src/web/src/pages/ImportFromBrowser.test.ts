import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ImportDetail } from '@/api'
import { startPageImportOf } from '@/features/import/importSource'
import { clearOffline } from '@/features/offline/offlineStore'
import { pageKind, readyWord } from '@/features/import/importBookmark'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'

// jsdom's FormData cannot carry a node File, so what the page sends is read at the call and the multipart request is the acceptance journey's.
vi.mock('@/features/import/importSource', async (importOriginal) => {
  const actual = await importOriginal<typeof import('@/features/import/importSource')>()
  return { ...actual, startPageImportOf: vi.fn(actual.startPageImportOf) }
})

const imports = `/api/households/${householdId}/imports`
const pages = `${imports}/pages`
const importId = '33333333-0000-4000-8000-000000000001'
const base = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
}
const makeQueuedResponse = () =>
  Response.json(
    { id: importId, url: 'https://cook.example/pancakes', state: 'Fetched', startedBy: cook.id, startedAt: '2026-12-08T10:00:00Z', failure: null, snapshot: null, draft: null, duplicates: [] },
    { status: 202 },
  )
const makeRefusalResponse = (status: number, slug: string, detail: string) =>
  Response.json({ type: `urn:kungfood:problem:${slug}`, title: slug, status, detail }, { status, headers: { 'Content-Type': 'application/problem+json' } })

const sent = { kind: pageKind, url: 'https://cook.example/pancakes?x=1#top', title: 'Pancakes <b>Best</b>', html: '<html><body><p>Hi</p><input value="secret"><script>x()</script></body></html>' }
const opener = { postMessage: vi.fn() }
const send = (data: unknown = sent, over: { source?: unknown; origin?: string } = {}) =>
  window.dispatchEvent(Object.assign(new Event('message'), { data, origin: 'https://cook.example', source: opener, ...over }))

type App = Awaited<ReturnType<typeof mountRoutedApp>>
const mounted: App[] = []
async function open(answers: Record<string, () => Response> = {}, withOpener = true) {
  Object.defineProperty(window, 'opener', { value: withOpener ? opener : null, configurable: true })
  const app = await mountRoutedApp('/recipes/import/from-browser', { ...base, ...answers })
  mounted.push(app)
  return app
}
const heading = (app: App) => app.root.querySelector('h1')!.textContent

beforeEach(async () => {
  await clearOffline()
  opener.postMessage.mockClear()
  vi.mocked(startPageImportOf).mockClear()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.useRealTimers()
  Object.defineProperty(window, 'opener', { value: null, configurable: true })
})

describe('the page that opens from the bookmark', () => {
  it('waits for the page and asks the opener for it', async () => {
    const app = await open()

    expect(heading(app)).toBe('Waiting for the page…')
    expect(opener.postMessage).toHaveBeenCalledWith(readyWord, '*')
    expect(document.activeElement).toBe(app.root.querySelector('h1'))
  })

  it('asks "Bring in this page?" with the title as text and the host, and sends nothing yet', async () => {
    const app = await open()

    send()
    await app.settle()

    expect(heading(app)).toBe('Bring in this page?')
    expect(app.root.querySelector('[data-page-title]')!.textContent).toBe('Pancakes <b>Best</b>')
    expect(app.root.querySelector('[data-page-title] b')).toBeNull()
    expect(app.root.querySelector('[data-page-host]')!.textContent).toBe('cook.example')
    expect(document.activeElement).toBe(app.root.querySelector('h1'))
    expect(app.requests.filter((r) => r.method === 'POST')).toEqual([])
  })

  it('leaves out a blank title', async () => {
    const app = await open()

    send({ ...sent, title: '  ' })
    await app.settle()

    expect(app.root.querySelector('[data-page-title]')).toBeNull()
    expect(app.root.querySelector('[data-page-host]')).not.toBeNull()
  })

  it('keeps waiting when a message is not a page from the opener', async () => {
    const app = await open()

    send(sent, { source: {} })
    await app.settle()

    expect(heading(app)).toBe('Waiting for the page…')
  })

  it('sends the cleaned page and its address on the press, then opens the import', async () => {
    const started = (await makeQueuedResponse().json()) as ImportDetail
    vi.mocked(startPageImportOf).mockResolvedValueOnce(started)
    const app = await open({ [`GET ${imports}/${importId}`]: makeQueuedResponse })
    send()
    await app.settle()

    app.button('Get the recipe').click()
    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/recipes/import/${importId}`))

    const [url, html] = vi.mocked(startPageImportOf).mock.calls[0]!
    expect(url).toBe(sent.url)
    expect(html.startsWith('<!doctype html>')).toBe(true)
    expect(html).toContain('<p>Hi</p>')
    expect(html).not.toContain('secret')
    expect(html).not.toContain('x()')
  })

  it('uses the first good page and stops listening', async () => {
    const app = await open()
    send()
    await app.settle()

    send({ ...sent, title: 'Second', url: 'https://cook.example/second' })
    await app.settle()

    expect(app.root.querySelector('[data-page-title]')!.textContent).toBe('Pancakes <b>Best</b>')
  })

  it.each([
    ['a refusal', () => makeRefusalResponse(413, 'import-page-too-large', 'The page is larger than 5 MB, so it cannot be imported. Paste the recipe\'s text instead.'), 'The page is larger than 5 MB, so it cannot be imported. Paste the recipe\'s text instead.'],
    ['no connection', () => { throw new TypeError('Failed to fetch') }, 'Importing needs a connection. Try again when you are back online.'],
  ])('shows %s and keeps the button', async (_, answer, message) => {
    const app = await open({ [`POST ${pages}`]: answer as () => Response })
    send()
    await app.settle()

    app.button('Get the recipe').click()
    await vi.waitFor(() => expect(app.root.textContent).toContain('The import was not started'))

    expect(app.root.textContent).toContain(message)
    expect(app.button('Get the recipe')).toBeTruthy()
    expect(app.where().name).toBe('import-from-browser')
  })

  it('says no page arrived at once when there is no opener, and offers to paste text', async () => {
    const app = await open({}, false)

    expect(heading(app)).toBe('No page arrived')
    expect(app.root.textContent).toContain("Press the bookmark again on the recipe's page, or paste the recipe's text.")
    app.root.querySelector<HTMLAnchorElement>('a[href="/recipes/import?source=text"]')!.click()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes/import?source=text'))
  })

  it('says no page arrived after ten seconds, and a page that comes late replaces that', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
    const app = await open()

    await vi.advanceTimersByTimeAsync(9_999)
    expect(heading(app)).toBe('Waiting for the page…')
    await vi.advanceTimersByTimeAsync(1)
    expect(heading(app)).toBe('No page arrived')

    send()
    await app.settle()
    expect(heading(app)).toBe('Bring in this page?')
  })

  it('announces the state politely', async () => {
    const app = await open()
    send()
    await app.settle()

    const status = app.root.querySelector('[role="status"]')!
    expect(status.getAttribute('aria-live')).toBe('polite')
    expect(status.textContent).toContain('Bring in this page?')
  })
})
