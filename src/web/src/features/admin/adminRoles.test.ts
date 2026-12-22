import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AdminAccount, AdminAccountList } from '@/api'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { chooseFromMenu, findMenuButton } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog } from '@/test/queries'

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

type Extra = Record<string, (request: Request) => Response>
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

const dialogText = () => findDialog()?.textContent?.replace(/\s+/g, ' ').trim()
const press = (label: string) => [...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.includes(label))!.click()
const menuFor = (app: Awaited<ReturnType<typeof open>>, email: string) => findMenuButton(app.root, `Actions for ${email}`)!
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

    await chooseFromMenu(menuFor(app, ben.email), 'Make admin')

    expect(dialogText()).toContain('Make ben@example.test an admin?')
    expect(dialogText()).toContain('They can manage every account and household on this server.')
    press('Make admin')
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(requestsTo(app, 'POST')).toHaveLength(1)
  })

  it('offers Remove admin for an admin and, for one’s own account, warns about losing the admin pages', async () => {
    const app = await open()

    await chooseFromMenu(menuFor(app, ana.email), 'Remove admin')

    expect(dialogText()).toContain('Remove admin from ana@example.test?')
    expect(dialogText()).toContain('You will lose access to the admin pages.')
    press('Cancel')
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(requestsTo(app, 'DELETE')).toHaveLength(0)
  })

  it('goes to the start page after removing one’s own admin', async () => {
    let admin = true
    const app = await open(
      { [`DELETE /api/admin/accounts/${ana.id}/admin`]: () => ((admin = false), new Response(null, { status: 204 })) },
      () => ({ ...ana, isInstanceAdmin: admin }),
    )

    await chooseFromMenu(menuFor(app, ana.email), 'Remove admin')
    press('Remove admin')

    await vi.waitFor(() => expect(app.where().path).toBe('/recipes'))
  })

  it('shows the server’s refusal for the last admin in the dialog', async () => {
    const app = await open({ [`DELETE /api/admin/accounts/${ana.id}/admin`]: () => makeProblemResponse(409, 'last-admin', 'The server needs at least one admin.') })

    await chooseFromMenu(menuFor(app, ana.email), 'Remove admin')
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

    await chooseFromMenu(menuFor(app, ben.email), 'Make admin')
    press('Make admin')
    await vi.waitFor(() => expect(dialogText()).toContain('Sign in again'))

    expect(dialogText()).toContain('For your safety, sign in again to continue.')
    const email = findDialog()!.querySelector<HTMLInputElement>('input[type="email"]')!
    expect(email.value).toBe('ana@example.test')
    expect(email.readOnly).toBe(true)
    expect(dialogText()).toContain('Use a passkey')
    expect(dialogText()).toContain('Use your password')
    expect(dialogText()).toContain('Continue with Google')

    press('Use a passkey')
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(calls).toBe(2)
  })

  it('goes to the start page when signing in again comes back as another account', async () => {
    let calls = 0
    const app = await open({
      [`POST /api/admin/accounts/${ben.id}/admin`]: () => (++calls, makeProblemResponse(403, 'sign-in-again', 'Sign in again to continue.')),
      'POST /api/auth/sign-in/finish': () => Response.json({ ...cook, id: ben.id, email: ben.email }),
    })

    await chooseFromMenu(menuFor(app, ben.email), 'Make admin')
    press('Make admin')
    await vi.waitFor(() => expect(dialogText()).toContain('Sign in again'))
    press('Use a passkey')

    await vi.waitFor(() => expect(app.where().path).toBe('/recipes'))
    expect(calls).toBe(1)
  })
})
