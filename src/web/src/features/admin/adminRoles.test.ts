import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AdminAccount, AdminAccountList } from '@/api'
import { useSessionStore } from '@/features/session/useSessionStore'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

let browser: ReturnType<typeof stubPasskeyBrowser>
const apps: { unmount(): void }[] = []

const ana = { ...cook, id: '11111111-0000-4000-8000-000000000001', email: 'ana@example.test', displayName: 'Ana', isInstanceAdmin: true }
const makeAccount = (id: string, email: string, isInstanceAdmin: boolean): AdminAccount => ({
  id,
  email,
  displayName: email.split('@')[0]!,
  createdAt: null,
  lastSignInAt: null,
  signInMethods: ['passkey'],
  households: [],
  isInstanceAdmin,
  isDisabled: false,
})
const anaAccount = makeAccount(ana.id, ana.email, true)
const ben = makeAccount('11111111-0000-4000-8000-000000000002', 'ben@example.test', false)
const makePage = (accounts: AdminAccount[]): AdminAccountList => ({ accounts, total: accounts.length, page: 1, pageSize: 50 })

const methods = { passkeys: 1, externalLogins: [{ provider: 'google', subject: 'sub-1', linkedAt: '2026-12-07T10:00:00Z' }], password: true }

type Extra = Record<string, (request: Request) => Response | Promise<Response>>
const open = async (extra: Extra = {}, me: () => object = () => ana) => {
  const app = await mountRoutedApp(
    '/admin/accounts',
    {
      'GET /api/auth/me': () => Response.json(me()),
      'GET /api/auth/providers': () => Response.json({ google: true }),
      'GET /api/auth/sign-in-methods': () => Response.json(methods),
      'GET /api/admin/overview': () => Response.json({ instanceAdmins: 2 }),
      'GET /api/admin/accounts': () => Response.json(makePage([anaAccount, ben])),
      'POST /api/auth/sign-in/begin': () => Response.json({ challenge: 'BAUG' }),
      ...extra,
    },
    true,
  )
  apps.push(app)
  return app
}

// The panel is a dialog too, so the one asked in front of it is the last.
const findAsked = () => [...document.body.querySelectorAll<HTMLElement>('[role="dialog"]')].filter((d) => !d.querySelector('[data-account-panel]')).at(-1) ?? null
const readAskedText = () => readText(findAsked())
const press = (label: string) => [...findAsked()!.querySelectorAll('button')].find((b) => b.textContent?.includes(label))!.click()

/** Opens an account's panel and presses one of its actions. */
async function chooseFromPanel(app: Awaited<ReturnType<typeof open>>, email: string, label: string) {
  ;[...app.root.querySelectorAll<HTMLElement>('[data-account]')].find((row) => row.textContent?.includes(email))!.click()
  const find = () => [...document.body.querySelectorAll<HTMLButtonElement>('[data-account-panel] button')].find((b) => readText(b) === label)
  await vi.waitFor(() => expect(find()).toBeDefined())
  find()!.click()
  await vi.waitFor(() => expect(findAsked()).not.toBeNull())
}
const requestsTo = (app: Awaited<ReturnType<typeof open>>, method: string) => app.requests.filter((r) => r.method === method && new URL(r.url).pathname.endsWith('/admin') )

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  apps.splice(0).forEach((app) => app.unmount())
  browser.restore()
  vi.unstubAllGlobals()
})

describe('making and removing an admin', () => {
  it('asks "Make ben@example.test an admin?" with what it means, and makes them one on Make admin', async () => {
    const app = await open({ [`POST /api/admin/accounts/${ben.id}/admin`]: () => new Response(null, { status: 204 }) })

    await chooseFromPanel(app, ben.email, 'Make admin')

    expect(readAskedText()).toContain('Make ben@example.test an admin?')
    expect(readAskedText()).toContain('They can manage every account and household on this server.')
    press('Make admin')
    await vi.waitFor(() => expect(findAsked()).toBeNull())
    expect(requestsTo(app, 'POST')).toHaveLength(1)
  })

  it('offers Remove admin for an admin and, for one’s own account, warns about losing the admin pages', async () => {
    const app = await open()

    await chooseFromPanel(app, ana.email, 'Remove admin')

    expect(readAskedText()).toContain('Remove admin from ana@example.test?')
    expect(readAskedText()).toContain('You will lose access to the admin pages.')
    press('Cancel')
    await vi.waitFor(() => expect(findAsked()).toBeNull())
    expect(requestsTo(app, 'DELETE')).toHaveLength(0)
  })

  it('goes to the start page after removing one’s own admin', async () => {
    let admin = true
    const app = await open(
      { [`DELETE /api/admin/accounts/${ana.id}/admin`]: () => ((admin = false), new Response(null, { status: 204 })) },
      () => ({ ...ana, isInstanceAdmin: admin }),
    )

    await chooseFromPanel(app, ana.email, 'Remove admin')
    press('Remove admin')

    // The start page loads its code the first time, which can pass a second on a cold cache.
    await vi.waitFor(() => expect(app.where().path).toBe('/'), 5000)
  })

  it('shows the server’s refusal for the last admin in the dialog', async () => {
    const app = await open({ [`DELETE /api/admin/accounts/${ana.id}/admin`]: () => makeProblemResponse(409, 'last-admin', 'The server needs at least one admin.') })

    await chooseFromPanel(app, ana.email, 'Remove admin')
    press('Remove admin')

    await expectToast('The server needs at least one admin.')
    expect(app.where().path).toBe('/admin/accounts')
  })

  it('switches to signing in again when the API asks for it, and retries by itself after a passkey', async () => {
    let calls = 0
    const app = await open({
      [`POST /api/admin/accounts/${ben.id}/admin`]: () =>
        ++calls === 1 ? makeProblemResponse(403, 'sign-in-again', 'Sign in again to continue.') : new Response(null, { status: 204 }),
      'POST /api/auth/sign-in/finish': () => Response.json(ana),
    })

    await chooseFromPanel(app, ben.email, 'Make admin')
    press('Make admin')
    await vi.waitFor(() => expect(readAskedText()).toContain('Sign in again'))

    expect(readAskedText()).toContain('For your safety, sign in again to continue.')
    const email = findAsked()!.querySelector<HTMLInputElement>('input[type="email"]')!
    expect(email.value).toBe('ana@example.test')
    expect(email.readOnly).toBe(true)
    expect(readAskedText()).toContain('Use a passkey')
    expect(readAskedText()).toContain('Use your password')
    expect(readAskedText()).toContain('Continue with Google')

    press('Use a passkey')
    await vi.waitFor(() => expect(findAsked()).toBeNull())
    expect(calls).toBe(2)
  })

  it('goes to the start page when signing in again comes back as another account', async () => {
    let calls = 0
    const app = await open({
      [`POST /api/admin/accounts/${ben.id}/admin`]: () => (++calls, makeProblemResponse(403, 'sign-in-again', 'Sign in again to continue.')),
      'POST /api/auth/sign-in/finish': () => Response.json({ ...cook, id: ben.id, email: ben.email }),
    })

    await chooseFromPanel(app, ben.email, 'Make admin')
    press('Make admin')
    await vi.waitFor(() => expect(readAskedText()).toContain('Sign in again'))
    press('Use a passkey')

    await vi.waitFor(() => expect(app.where().path).toBe('/'))
    expect(calls).toBe(1)
  })

  it('goes to the start page for another account even when signing in was cancelled meanwhile', async () => {
    let release = () => {}
    const passed = new Promise<void>((resolve) => (release = resolve))
    const app = await open({
      [`POST /api/admin/accounts/${ben.id}/admin`]: () => makeProblemResponse(403, 'sign-in-again', 'Sign in again to continue.'),
      'POST /api/auth/sign-in/finish': async () => (await passed, Response.json({ ...cook, id: ben.id, email: ben.email })),
    })
    await chooseFromPanel(app, ben.email, 'Make admin')
    press('Make admin')
    await vi.waitFor(() => expect(readAskedText()).toContain('Sign in again'))
    press('Use a passkey')
    press('Cancel')
    await vi.waitFor(() => expect(findAsked()).toBeNull())

    release()

    await vi.waitFor(() => expect(app.where().path).toBe('/'))
  })

  it('stays signed in after a wrong password, and goes on with the right one', async () => {
    let calls = 0
    let tries = 0
    const app = await open({
      [`POST /api/admin/accounts/${ben.id}/admin`]: () =>
        ++calls === 1 ? makeProblemResponse(403, 'sign-in-again', 'Sign in again to continue.') : new Response(null, { status: 204 }),
      'POST /api/auth/sign-in/password': () =>
        ++tries === 1 ? makeProblemResponse(401, 'sign-in-failed', 'That email and password did not sign you in.') : Response.json(ana),
    })
    await chooseFromPanel(app, ben.email, 'Make admin')
    press('Make admin')
    await vi.waitFor(() => expect(readAskedText()).toContain('Sign in again'))

    press('Use your password')
    await expectToast(/email and password/)
    expect(useSessionStore().status).toBe('signedIn')
    expect(app.where().path).toBe('/admin/accounts')
    expect(calls).toBe(1)

    press('Use your password')
    await vi.waitFor(() => expect(findAsked()).toBeNull())
    expect(calls).toBe(2)
    expect(app.where().path).toBe('/admin/accounts')
  })

  it('stays signed in when the server refuses the passkey', async () => {
    const app = await open({
      [`POST /api/admin/accounts/${ben.id}/admin`]: () => makeProblemResponse(403, 'sign-in-again', 'Sign in again to continue.'),
      'POST /api/auth/sign-in/finish': () => makeProblemResponse(401, 'sign-in-failed', 'That passkey did not sign you in.'),
    })
    await chooseFromPanel(app, ben.email, 'Make admin')
    press('Make admin')
    await vi.waitFor(() => expect(readAskedText()).toContain('Sign in again'))

    press('Use a passkey')
    await expectToast('That passkey did not sign you in.')
    expect(useSessionStore().status).toBe('signedIn')
    expect(readAskedText()).toContain('Sign in again')
  })
})

describe('a role change and its row', () => {
  /** Ben's Make admin, answered when released. */
  async function makeBenAdmin(answer: () => Response) {
    let admin = false
    let release = () => {}
    const passed = new Promise<void>((resolve) => (release = resolve))
    const app = await open({
      'GET /api/admin/accounts': () => Response.json(makePage([anaAccount, { ...ben, isInstanceAdmin: admin }])),
      [`POST /api/admin/accounts/${ben.id}/admin`]: async () => {
        await passed
        const response = answer()
        admin = response.ok
        return response
      },
    })
    await chooseFromPanel(app, ben.email, 'Make admin')
    press('Make admin')
    await app.settle()
    return { app, release }
  }
  const readRow = (app: Awaited<ReturnType<typeof open>>) => readText([...app.root.querySelectorAll('[data-account]')][1]!)
  const done = () => new Response(null, { status: 204 })

  async function leavePanel(app: Awaited<ReturnType<typeof open>>) {
    app.router.back()
    await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"]')).toBeNull())
  }

  it('shows Admin on the row afterwards', async () => {
    const { app, release } = await makeBenAdmin(done)

    release()

    await vi.waitFor(() => expect(readRow(app)).toContain('Admin'))
  })

  it('holds Cancel while it runs, and still shows Admin on the row when its panel has gone', async () => {
    const { app, release } = await makeBenAdmin(done)
    expect([...findAsked()!.querySelectorAll('button')].find((b) => readText(b) === 'Cancel')!.disabled).toBe(true)
    await leavePanel(app)

    release()

    await vi.waitFor(() => expect(readRow(app)).toContain('Admin'))
  })

  it('names the account when it is refused after its panel has gone', async () => {
    const { app, release } = await makeBenAdmin(() => makeProblemResponse(409, 'x', 'Refused.'))
    await leavePanel(app)

    release()

    await expectToast('ben@example.test: Refused.')
  })
})

describe('Cancel on signing in again', () => {
  it('is held only while the action runs again', async () => {
    let finishSignIn = () => {}
    const signedIn = new Promise<void>((resolve) => (finishSignIn = resolve))
    let finishChange = () => {}
    const changed = new Promise<void>((resolve) => (finishChange = resolve))
    let calls = 0
    const app = await open({
      [`POST /api/admin/accounts/${ben.id}/admin`]: async () => {
        if (++calls === 1) return makeProblemResponse(403, 'sign-in-again', 'Sign in again to continue.')
        await changed
        return new Response(null, { status: 204 })
      },
      'POST /api/auth/sign-in/finish': async () => (await signedIn, Response.json(ana)),
    })
    const findCancel = () => [...findAsked()!.querySelectorAll('button')].find((b) => readText(b) === 'Cancel')!
    await chooseFromPanel(app, ben.email, 'Make admin')
    press('Make admin')
    await vi.waitFor(() => expect(readAskedText()).toContain('Sign in again'))
    press('Use a passkey')
    await app.settle()
    expect(findCancel().disabled).toBe(false)

    finishSignIn()

    await vi.waitFor(() => expect(calls).toBe(2))
    expect(findCancel().disabled).toBe(true)
    finishChange()
    await vi.waitFor(() => expect(findAsked()).toBeNull())
  })
})
