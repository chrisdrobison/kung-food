import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline, writeOffline } from '@/features/offline/offlineStore'
import { getReturnTarget } from '@/features/session/sessionGuard'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { readToasts } from '@/test/toasts'
import { readText } from '@/test/queries'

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

const cabin = { ...household, id: '22222222-0000-4000-8000-000000000002', name: 'Cabin' }
const cabinBase = `/api/households/${cabin.id}`
const pick = (app: App, id: string) => {
  const select = app.root.querySelector<HTMLSelectElement>('[data-cookbook-join-household] select')!
  select.value = id
  select.dispatchEvent(new Event('change', { bubbles: true }))
}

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
  it('offers one button and no choice with one household, and adds the cookbook with the token from the address', async () => {
    const app = await open(`/cookbooks/join#${token}`)
    await vi.waitFor(() => expect(add(app)).not.toBeNull())

    expect(app.root.querySelector('h1')!.textContent).toBe('Someone shared a cookbook with you')
    expect(add(app).textContent).toContain('Put it on your shelf')
    expect(app.root.querySelector('select')).toBeNull()
    expect(app.requests.some((r) => new URL(r.url).pathname.endsWith('/accept'))).toBe(false)

    add(app).click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe(`/cookbooks/shared/${bakeId}`))
    expect(accepted).toEqual([{ token }])
  })

  it('asks which household with two, adds it to the one chosen and then works in that one', async () => {
    const asked: string[] = []
    const app = await open(`/cookbooks/join#${token}`, {
      'GET /api/households': () => Response.json([household, cabin]),
      [`POST ${cabinBase}/shared-cookbooks/accept`]: async (request) => {
        accepted.push(await request.json())
        asked.push(cabin.id)
        return Response.json({ id: bakeId, name: 'Weeknights', recipeCount: 0, householdName: 'The Nguyens' })
      },
      [`GET ${cabinBase}/cookbooks`]: () => Response.json([]),
      [`GET ${cabinBase}/shared-cookbooks`]: () => Response.json([]),
      [`GET ${cabinBase}/shared-cookbooks/${bakeId}`]: () => Response.json({ id: bakeId, name: 'Weeknights', householdName: 'The Nguyens', role: 'Viewer', colour: 'Green', recipes: [], sections: [] }),
    })
    await vi.waitFor(() => expect(add(app)).not.toBeNull())
    const select = app.root.querySelector<HTMLSelectElement>('[data-cookbook-join-household] select')!
    expect(app.root.querySelector('[data-cookbook-join-household] label')!.textContent).toBe('Household')
    expect(select.value).toBe(householdId)

    pick(app, cabin.id)
    await app.settle()
    add(app).click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-cookbook-page]')).not.toBeNull())
    expect(asked).toEqual([cabin.id])
    expect(app.requests.some((r) => new URL(r.url).pathname === `${cabinBase}/shared-cookbooks/${bakeId}`)).toBe(true)
  })

  it('gives the choice to an account with two households that started without reaching the server', async () => {
    await writeOffline('household', householdId)
    let asked = 0
    const app = await open(`/cookbooks/join#${token}`, {
      'GET /api/households': () => {
        asked += 1
        if (asked === 1) throw new TypeError('Failed to fetch')
        return Response.json([household, cabin])
      },
    })

    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-join-household] select')).not.toBeNull())
  })

  it('offers no button until the households are known, and reads them again when asked', async () => {
    await writeOffline('household', householdId)
    let online = false
    const app = await open(`/cookbooks/join#${token}`, {
      'GET /api/households': () => {
        if (!online) throw new TypeError('Failed to fetch')
        return Response.json([household, cabin])
      },
    })
    const findRetry = () => app.root.querySelector<HTMLButtonElement>('[data-cookbook-join-retry]')
    await vi.waitFor(() => expect(readToasts()).toHaveLength(1))
    await vi.waitFor(() => expect(findRetry()).not.toBeNull())
    expect(add(app)).toBeNull()

    findRetry()!.click()
    await app.settle()
    expect(add(app)).toBeNull()

    online = true
    findRetry()!.click()

    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-join-household] select')).not.toBeNull())
    expect(add(app)).not.toBeNull()
    expect(findRetry()).toBeNull()
  })

  it('does not offer a suspended household', async () => {
    const shed = { ...household, id: '33333333-0000-4000-8000-000000000003', name: 'Shed', suspended: true }
    const app = await open(`/cookbooks/join#${token}`, { 'GET /api/households': () => Response.json([household, cabin, shed]) })
    await vi.waitFor(() => expect(add(app)).not.toBeNull())

    expect([...app.root.querySelectorAll('[data-cookbook-join-household] option')].map((o) => o.textContent?.trim())).toEqual([household.name, 'Cabin'])
  })

  it('keeps the page and the choice when the household chosen turns out to be suspended', async () => {
    const sentence = "This household is suspended by the server's admin."
    const app = await open(`/cookbooks/join#${token}`, {
      'GET /api/households': () => Response.json([household, cabin]),
      [`POST ${base}/shared-cookbooks/accept`]: () => makeProblemResponse(403, 'household-suspended', sentence),
    })
    await vi.waitFor(() => expect(add(app)).not.toBeNull())

    add(app).click()

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-cookbook-join-already]'))).toBe(sentence))
    expect(app.root.querySelector('[data-cookbook-join-refusal]')).toBeNull()
    expect(app.root.querySelector('[data-cookbook-join-household] select')).not.toBeNull()
  })

  it('keeps the page and the choice when the household chosen has the cookbook itself', async () => {
    const app = await open(`/cookbooks/join#${token}`, {
      'GET /api/households': () => Response.json([household, cabin]),
      [`POST ${base}/shared-cookbooks/accept`]: () => makeProblemResponse(409, 'cookbook-already-yours', "That cookbook is already your household's own."),
      [`POST ${cabinBase}/shared-cookbooks/accept`]: () => Response.json({ id: bakeId, name: 'Weeknights', recipeCount: 0, householdName: 'The Nguyens' }),
    })
    await vi.waitFor(() => expect(add(app)).not.toBeNull())

    add(app).click()

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-cookbook-join-already]'))).toBe("That cookbook is already your household's own."))
    expect(app.root.querySelector('[data-cookbook-join-refusal]')).toBeNull()
    pick(app, cabin.id)
    await app.settle()
    expect(app.root.querySelector('[data-cookbook-join-already]')).toBeNull()
    add(app).click()
    await vi.waitFor(() => expect(app.where().name).toBe('shared-cookbook'))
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

  it.each([
    ['could not be reached', () => Promise.reject(new TypeError('Failed to fetch'))],
    ['failed', () => new Response(null, { status: 503 })],
  ])('keeps the button when the server %s, so the link can be tried again', async (_, fail) => {
    let reachable = false
    const app = await open(`/cookbooks/join#${token}`, {
      [`POST ${base}/shared-cookbooks/accept`]: () => {
        if (!reachable) return fail()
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
