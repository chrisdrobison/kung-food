import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household } from '@/test/recipeFakes'
import { readToasts } from '@/test/toasts'

const token = 'dG9rZW50b2tlbnRva2VudG9rZW50b2tlbnRva2VudG9rZW4'
const mapleId = '11111111-0000-4000-8000-000000000002'
const maple = { ...household, id: mapleId, name: 'Maple Street', role: 'Member' }
const notUsable = 'That link cannot be used. It may have expired, been used or been withdrawn.'

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, (request: Request) => Response | Promise<Response>>

let apps: App[]
let accepted: unknown[]
let joined: boolean
let browser: ReturnType<typeof stubPasskeyBrowser>

const visitor: Answers = {}
const buildSignedInRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json(joined ? [household, maple] : [household]),
  'POST /api/invitations/accept': async (request) => {
    accepted.push(await request.json())
    joined = true
    return Response.json(maple)
  },
  ...extra,
})

const text = (app: App, selector: string) => app.root.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim()
const join = (app: App) => app.root.querySelector<HTMLButtonElement>('[data-invitation-join]')!
const link = (app: App, label: string) => [...app.root.querySelectorAll('a')].find((a) => a.textContent?.includes(label))!
const acceptCalls = (app: App) => app.requests.filter((r) => new URL(r.url).pathname === '/api/invitations/accept')

async function open(path: string, answers: Answers) {
  const app = await mountRoutedApp(path, answers)
  apps.push(app)
  return app
}

beforeEach(async () => {
  apps = []
  accepted = []
  joined = false
  sessionStorage.clear()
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

describe('the invitation page, for a visitor', () => {
  it('says what the link is, offers to sign in or create an account, and asks the server nothing', async () => {
    const app = await open(`/households/join#${token}`, visitor)
    await app.settle()

    expect(app.where().name).toBe('household-join')
    expect(text(app, 'h1')).toBe('You’re invited to join a household')
    expect(app.root.textContent).toContain('Share recipes, the week’s plan and the shopping list.')
    expect(link(app, 'Create an account').compareDocumentPosition(link(app, 'I have an account')) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(link(app, 'I have an account').getAttribute('href')).toMatch(/^\/sign-in\?redirect=(\/|%2F)households(\/|%2F)join$/)
    expect(link(app, 'Create an account').getAttribute('href')).toMatch(/^\/register\?redirect=(\/|%2F)households(\/|%2F)join$/)
    expect(join(app)).toBeNull()
    expect(acceptCalls(app)).toHaveLength(0)
    expect(app.requests.some((r) => new URL(r.url).pathname.includes('/households'))).toBe(false)
  })

  it('moves the token out of the address into this tab’s storage', async () => {
    const app = await open(`/households/join#${token}`, visitor)
    await app.settle()

    expect(app.where().fullPath).toBe('/households/join')
    expect(app.where().hash).toBe('')
    expect(sessionStorage.getItem('kungfood.invitation')).toBe(token)
    expect(app.requests.every((r) => !r.url.includes(token))).toBe(true)
  })

  it('finds the token again after signing in, and joins with it', async () => {
    let signed = false
    const app = await open(`/households/join#${token}`, {
      ...buildSignedInRoutes(),
      'GET /api/auth/me': () => (signed ? Response.json(cook) : makeProblemResponse(401, 'unauthorised', 'Sign in.')),
      'POST /api/auth/sign-in/begin': () => Response.json({ challenge: 'BAUG' }),
      'POST /api/auth/sign-in/finish': () => {
        signed = true
        return Response.json(cook)
      },
    })
    await app.settle()

    link(app, 'I have an account').click()
    await vi.waitFor(() => expect(app.where().name).toBe('sign-in'))
    expect(app.where().query.redirect).toBe('/households/join')
    app.button('Sign in with a passkey').click()
    await vi.waitFor(() => expect(join(app)).not.toBeNull())

    expect(app.where().name).toBe('household-join')
    join(app).click()
    await vi.waitFor(() => expect(accepted).toEqual([{ token }]))
  })

  it('refuses at once, without asking the server, when there is no token anywhere, and offers to sign in', async () => {
    const app = await open('/households/join', visitor)
    await app.settle()

    expect(text(app, 'h1')).toBe(notUsable)
    expect(link(app, 'Sign in')).toBeDefined()
    expect(link(app, 'Create an account')).toBeUndefined()
    expect(acceptCalls(app)).toHaveLength(0)
  })
})

describe('the invitation page, for someone signed in', () => {
  it('joins on request, works in the household joined and lands on Tonight', async () => {
    const app = await open(`/households/join#${token}`, buildSignedInRoutes())
    await vi.waitFor(() => expect(join(app)).not.toBeNull())

    expect(text(app, 'h1')).toBe('You’re invited to join a household')
    expect(app.root.textContent).toContain('Share recipes, the week’s plan and the shopping list.')
    expect(link(app, 'I have an account')).toBeUndefined()
    expect(acceptCalls(app)).toHaveLength(0)
    join(app).click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe('/'))
    expect(accepted).toEqual([{ token }])
    expect(useHouseholdStore().householdId).toBe(mapleId)
    expect(sessionStorage.getItem('kungfood.invitation')).toBeNull()
  })

  it('shows the refusal and forgets the token when the link cannot be used', async () => {
    const app = await open(
      `/households/join#${token}`,
      buildSignedInRoutes({ 'POST /api/invitations/accept': () => makeProblemResponse(404, 'invitation-not-usable', 'unused') }),
    )
    await vi.waitFor(() => expect(join(app)).not.toBeNull())

    join(app).click()

    await vi.waitFor(() => expect(text(app, 'h1')).toBe(notUsable))
    expect(join(app)).toBeNull()
    expect(link(app, 'Go to recipes').getAttribute('href')).toBe('/recipes')
    expect(sessionStorage.getItem('kungfood.invitation')).toBeNull()
  })

  it('refuses at once, without asking the server, when there is no token, and offers the recipes', async () => {
    const app = await open('/households/join', buildSignedInRoutes())
    await app.settle()

    expect(text(app, 'h1')).toBe(notUsable)
    expect(link(app, 'Go to recipes')).toBeDefined()
    expect(acceptCalls(app)).toHaveLength(0)
  })

  it('keeps the token and the button when the server could not be reached, so Join can be tried again', async () => {
    let reachable = false
    const app = await open(
      `/households/join#${token}`,
      buildSignedInRoutes({
        'POST /api/invitations/accept': () => {
          if (!reachable) throw new TypeError('Failed to fetch')
          return Response.json(maple)
        },
      }),
    )
    await vi.waitFor(() => expect(join(app)).not.toBeNull())

    join(app).click()
    await vi.waitFor(() => expect(readToasts()).toHaveLength(1))
    expect(text(app, 'h1')).toBe('You’re invited to join a household')
    expect(sessionStorage.getItem('kungfood.invitation')).toBe(token)

    reachable = true
    join(app).click()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/'))
  })
})
