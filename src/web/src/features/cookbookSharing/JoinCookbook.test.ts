import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { getReturnTarget } from '@/features/session/sessionGuard'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { readToasts } from '@/test/toasts'

const base = `/api/households/${householdId}`
const bakeId = '44444444-0000-4000-8000-000000000001'
const token = 'dG9rZW50b2tlbnRva2VudG9rZW50b2tlbnRva2VudG9rZW4'
const notUsable = 'That link cannot be used. It may have expired, been used or been withdrawn.'

type App = Awaited<ReturnType<typeof mountRoutedApp>>
let apps: App[]
let accepted: unknown[]
let browser: ReturnType<typeof stubPasskeyBrowser>

type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/cookbooks`]: () => Response.json([]),
  [`GET ${base}/shared-cookbooks`]: () => Response.json([]),
  [`GET ${base}/shared-cookbooks/${bakeId}`]: () =>
    Response.json({ id: bakeId, name: 'Weeknights', householdName: 'The Nguyens', recipes: [], sections: [] }),
  [`POST ${base}/shared-cookbooks/accept`]: async (request) => {
    accepted.push(await request.json())
    return Response.json({ id: bakeId, name: 'Weeknights', recipeCount: 0, householdName: 'The Nguyens' })
  },
  ...extra,
})

const add = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-cookbook-join]')!

beforeEach(async () => {
  apps = []
  accepted = []
  localStorage.clear()
  await clearOffline()
  browser = stubPasskeyBrowser()
})

afterEach(() => {
  for (const app of apps) {
    app.stop()
    app.unmount()
  }
  browser.restore()
})

async function open(path: string, extra: Answers = {}) {
  const app = await mountRoutedApp(path, buildAnswerRoutes(extra))
  apps.push(app)
  return app
}

describe('the join page', () => {
  it('offers one button, named for the household the app works in, and adds the cookbook with the token from the address', async () => {
    const app = await open(`/cookbooks/join#${token}`)
    await vi.waitFor(() => expect(add(app)).not.toBeNull())

    expect(app.root.querySelector('h1')!.textContent).toBe('A cookbook was shared with you.')
    expect(add(app).textContent).toContain('Add to Home')
    expect(app.requests.some((r) => new URL(r.url).pathname.endsWith('/accept'))).toBe(false)

    add(app).click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/cookbooks/shared/${bakeId}`))
    expect(accepted).toEqual([{ token }])
  })

  it('replaces the address, so the token is not left in the history', async () => {
    const app = await open(`/cookbooks/join#${token}`)
    await vi.waitFor(() => expect(add(app)).not.toBeNull())
    const before = app.router.options.history.state.position as number

    add(app).click()
    await vi.waitFor(() => expect(app.where().name).toBe('shared-cookbook'))

    expect(app.router.options.history.state.position).toBe(before)
    expect(app.where().hash).toBe('')
  })

  it('shows the sentence the server refuses with, and a way back to the cookbooks', async () => {
    const app = await open(`/cookbooks/join#${token}`, {
      [`POST ${base}/shared-cookbooks/accept`]: () => makeProblemResponse(409, 'cookbook-already-yours', "That cookbook is already your household's own."),
    })
    await vi.waitFor(() => expect(add(app)).not.toBeNull())

    add(app).click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-join-refusal]')).not.toBeNull())
    expect(app.root.querySelector('[data-cookbook-join-refusal]')!.textContent).toBe("That cookbook is already your household's own.")
    expect(add(app)).toBeNull()
    expect(app.root.querySelector('[data-cookbook-join-back]')!.getAttribute('href')).toBe('/cookbooks')
  })

  it('keeps the button when the server could not be reached, so the link can be tried again', async () => {
    let reachable = false
    const app = await open(`/cookbooks/join#${token}`, {
      [`POST ${base}/shared-cookbooks/accept`]: () => {
        if (!reachable) throw new TypeError('Failed to fetch')
        return Response.json({ id: bakeId, name: 'Weeknights', recipeCount: 0, householdName: 'The Nguyens' })
      },
    })
    await vi.waitFor(() => expect(add(app)).not.toBeNull())

    add(app).click()
    await vi.waitFor(() => expect(readToasts()).toHaveLength(1))
    expect(app.root.querySelector('[data-cookbook-join-refusal]')).toBeNull()

    reachable = true
    add(app).click()
    await vi.waitFor(() => expect(app.where().name).toBe('shared-cookbook'))
  })

  it('refuses at once, without asking the server, when the address has no token', async () => {
    const app = await open('/cookbooks/join')
    await app.settle()

    expect(app.root.querySelector('[data-cookbook-join-refusal]')!.textContent).toBe(notUsable)
    expect(app.root.textContent).toContain('All cookbooks')
    expect(add(app)).toBeNull()
    expect(app.requests.some((r) => new URL(r.url).pathname.endsWith('/accept'))).toBe(false)
  })

  it('keeps the token through signing in', async () => {
    let signedIn = false
    const app = await open(`/cookbooks/join#${token}`, {
      'GET /api/auth/me': () => (signedIn ? Response.json(cook) : makeProblemResponse(401, 'unauthorised', 'Sign in.')),
      'POST /api/auth/sign-in/begin': () => Response.json({ challenge: 'BAUG' }),
      'POST /api/auth/sign-in/finish': () => {
        signedIn = true
        return Response.json(cook)
      },
    })
    expect(app.where().name).toBe('sign-in')
    expect(app.where().query.redirect).toBe(`/cookbooks/join#${token}`)

    app.button('Sign in with a passkey').click()
    await vi.waitFor(() => expect(add(app)).not.toBeNull())

    expect(app.where().hash).toBe(`#${token}`)
    add(app).click()
    await vi.waitFor(() => expect(accepted).toEqual([{ token }]))
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-cookbook-page]')).not.toBeNull())
  })

  it('also carries the token back from register', () => {
    expect(getReturnTarget({ query: { redirect: `/cookbooks/join#${token}` } })).toBe(`/cookbooks/join#${token}`)
  })
})
