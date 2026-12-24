import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AdminAccount, AdminAccountList } from '@/api'
import { describeAction } from '@/features/admin/adminActivityText'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { chooseFromMenu, findMenuButton, readMenuEntries } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, readDialogText } from '@/test/queries'

let browser: ReturnType<typeof stubPasskeyBrowser>
const apps: { unmount(): void }[] = []

const ana = { ...cook, id: '11111111-0000-4000-8000-000000000001', email: 'ana@example.test', displayName: 'Ana', isInstanceAdmin: true }
const makeAccount = (id: string, email: string, isInstanceAdmin = false): AdminAccount => ({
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
const ben = makeAccount('11111111-0000-4000-8000-000000000002', 'ben@example.test')

const press = (label: string) => [...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === label)!
const field = () => findDialog()!.querySelector<HTMLInputElement>('input[name="confirm-email"]')!
const typeInto = async (value: string) => {
  field().value = value
  field().dispatchEvent(new Event('input', { bubbles: true }))
  await vi.waitFor(() => expect(field().value).toBe(value))
}
const posts = (app: { requests: Request[] }, path: string) => app.requests.filter((r) => r.method === 'POST' && new URL(r.url).pathname === path)

type Extra = Record<string, (request: Request) => Response>

const openOwnAccountPage = async (households: string[] = [], extra: Extra = {}) => {
  const app = await mountRoutedApp(
    '/account',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
      'GET /api/auth/account/deletion': () => Response.json({ households }),
      ...extra,
    },
    true,
  )
  apps.push(app)
  return app
}

const openAdminPage = async (extra: Extra = {}, households: string[] = []) => {
  const list: AdminAccountList = { accounts: [anaAccount, ben], total: 2, page: 1, pageSize: 50 }
  const app = await mountRoutedApp(
    '/admin/accounts',
    {
      'GET /api/auth/me': () => Response.json(ana),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
      'GET /api/admin/overview': () => Response.json({ instanceAdmins: 1 }),
      'GET /api/admin/accounts': () => Response.json(list),
      [`GET /api/admin/accounts/${ben.id}/deletion`]: () => Response.json({ households }),
      [`GET /api/admin/accounts/${ana.id}/deletion`]: () => Response.json({ households: [] }),
      ...extra,
    },
    true,
  )
  apps.push(app)
  return app
}

const section = (app: { root: HTMLElement }) => app.root.querySelector<HTMLElement>('[data-delete-account]')!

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

describe('deleting your own account', () => {
  it('is a button at the foot of the page, with nothing said of households on the page', async () => {
    const app = await openOwnAccountPage()

    expect(section(app).querySelector('button')!.textContent).toContain('Delete account')
    expect(app.root.textContent).not.toContain('What you made stays with your households.')
  })

  it('says what goes at once and lists the households deleted with it', async () => {
    const app = await openOwnAccountPage(['The Smiths', 'Weekend cabin'])

    section(app).querySelector<HTMLButtonElement>('[data-delete-account-open]')!.click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    await vi.waitFor(() => expect(readDialogText()).toContain('Also deleted'))

    expect(readDialogText()).toContain('Delete your account?')
    expect(readDialogText()).toContain('What you made stays with your households.')
    expect(readDialogText()).toContain('Your sign-ins, access tokens and connections are deleted at once. This cannot be undone.')
    expect(readDialogText()).toContain('Also deleted, since you are the only member: The Smiths, Weekend cabin.')
    expect(readDialogText()).toContain('Type your email to confirm')
  })

  it('says nothing about households when none goes with it', async () => {
    const app = await openOwnAccountPage([])

    section(app).querySelector<HTMLButtonElement>('[data-delete-account-open]')!.click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    await vi.waitFor(() => expect(app.requests.some((r) => r.url.endsWith('/api/auth/account/deletion'))).toBe(true))

    expect(readDialogText()).not.toContain('Also deleted')
  })

  it('keeps Delete account disabled until the email matches ignoring case, then deletes and ends up signed out at the start', async () => {
    const app = await openOwnAccountPage(['The Smiths'], { 'POST /api/auth/account/deletion': () => new Response(null, { status: 204 }), 'POST /api/auth/sign-out': () => makeProblemResponse(401, 'unauthorised', 'Sign in.') })

    section(app).querySelector<HTMLButtonElement>('[data-delete-account-open]')!.click()
    await vi.waitFor(() => expect(readDialogText()).toContain('Also deleted'))
    expect(press('Delete account').disabled).toBe(true)
    await typeInto('someone@example.com')
    expect(press('Delete account').disabled).toBe(true)
    await typeInto('COOK@example.com')
    await vi.waitFor(() => expect(press('Delete account').disabled).toBe(false))
    expect(posts(app, '/api/auth/account/deletion')).toHaveLength(0)
    press('Delete account').click()

    await vi.waitFor(() => expect(app.where().name).toBe('sign-in'))
    expect(await posts(app, '/api/auth/account/deletion')[0]!.json()).toEqual({ email: 'COOK@example.com' })
    expect(findDialog()).toBeNull()
  })

  it.each([
    ['the sign-out answers', () => makeProblemResponse(401, 'unauthorised', 'Sign in.')],
    [
      'the sign-out fails',
      () => {
        throw new TypeError('Failed to fetch')
      },
    ],
  ])('keeps nothing about the account on this device, also when %s', async (_name, signOut) => {
    localStorage.setItem('kf-last-sign-in', JSON.stringify({ accountId: cook.id, name: 'Cook', way: 'passkey' }))
    const app = await openOwnAccountPage([], { 'POST /api/auth/account/deletion': () => new Response(null, { status: 204 }), 'POST /api/auth/sign-out': signOut })

    section(app).querySelector<HTMLButtonElement>('[data-delete-account-open]')!.click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    await vi.waitFor(() => expect(posts(app, '/api/auth/account/deletion')).toHaveLength(0))
    await typeInto(cook.email)
    await vi.waitFor(() => expect(press('Delete account').disabled).toBe(false))
    press('Delete account').click()

    await vi.waitFor(() => expect(localStorage.getItem('kf-last-sign-in')).toBeNull())
    await vi.waitFor(() => expect(posts(app, '/api/auth/sign-out')).toHaveLength(1))
  })

  it('shows what the server refuses with and stays', async () => {
    const app = await openOwnAccountPage([], {
      'POST /api/auth/account/deletion': () => makeProblemResponse(409, 'last-admin', 'The server needs at least one admin.'),
    })

    section(app).querySelector<HTMLButtonElement>('[data-delete-account-open]')!.click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    await vi.waitFor(() => expect(app.requests.some((r) => r.url.endsWith('/api/auth/account/deletion'))).toBe(true))
    await typeInto(cook.email)
    await vi.waitFor(() => expect(press('Delete account').disabled).toBe(false))
    press('Delete account').click()

    await expectToast('The server needs at least one admin.')
    expect(app.where().path).toBe('/account')
  })

  it('asks to sign in again when the sign-in is old, and deletes by itself after a passkey', async () => {
    let calls = 0
    const app = await openOwnAccountPage([], {
      'POST /api/auth/account/deletion': () => (++calls === 1 ? makeProblemResponse(403, 'sign-in-again', 'Sign in again to continue.') : new Response(null, { status: 204 })),
      'POST /api/auth/sign-in/begin': () => Response.json({ challenge: 'BAUG' }),
      'POST /api/auth/sign-in/finish': () => Response.json(cook),
      'POST /api/auth/sign-out': () => makeProblemResponse(401, 'unauthorised', 'Sign in.'),
    })

    section(app).querySelector<HTMLButtonElement>('[data-delete-account-open]')!.click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    await vi.waitFor(() => expect(app.requests.some((r) => r.url.endsWith('/api/auth/account/deletion'))).toBe(true))
    await typeInto(cook.email)
    await vi.waitFor(() => expect(press('Delete account').disabled).toBe(false))
    press('Delete account').click()
    await vi.waitFor(() => expect(readDialogText()).toContain('Sign in again'))
    press('Use a passkey').click()

    await vi.waitFor(() => expect(app.where().name).toBe('sign-in'))
    expect(calls).toBe(2)
  })
})

describe('deleting an account as an admin', () => {
  it('adds Delete account last to every row’s menu, one’s own included', async () => {
    const app = await openAdminPage()

    expect((await readMenuEntries(findMenuButton(app.root, `Actions for ${ben.email}`)!)).map((e) => e.textContent?.trim())).toEqual(['Make admin', 'Disable account', 'Delete account'])
    expect((await readMenuEntries(findMenuButton(app.root, `Actions for ${ana.email}`)!)).map((e) => e.textContent?.trim())).toEqual(['Remove admin', 'Delete account'])
  })

  it('names the account, says what goes and lists the households deleted with it', async () => {
    const app = await openAdminPage({}, ['The Smiths'])

    await chooseFromMenu(findMenuButton(app.root, `Actions for ${ben.email}`)!, 'Delete account')
    await vi.waitFor(() => expect(readDialogText()).toContain('Also deleted'))

    expect(readDialogText()).toContain('Delete ben@example.test?')
    expect(readDialogText()).not.toContain('What you made stays with your households.')
    expect(readDialogText()).toContain('Their sign-ins, access tokens and connections are deleted at once. This cannot be undone.')
    expect(readDialogText()).toContain('Also deleted, since they are the only member: The Smiths.')
    expect(readDialogText()).toContain('Type ben@example.test to confirm')
  })

  it('deletes the account once its email is typed and reloads the list', async () => {
    localStorage.setItem('kf-last-sign-in', JSON.stringify({ accountId: ana.id, name: 'Ana', way: 'passkey' }))
    let gone = false
    const app = await openAdminPage({
      [`POST /api/admin/accounts/${ben.id}/deletion`]: () => ((gone = true), new Response(null, { status: 204 })),
      'GET /api/admin/accounts': () => Response.json({ accounts: gone ? [anaAccount] : [anaAccount, ben], total: gone ? 1 : 2, page: 1, pageSize: 50 }),
    })

    await chooseFromMenu(findMenuButton(app.root, `Actions for ${ben.email}`)!, 'Delete account')
    await vi.waitFor(() => expect(press('Cancel')).toBeTruthy())
    await vi.waitFor(() => expect(app.requests.some((r) => r.url.endsWith(`/api/admin/accounts/${ben.id}/deletion`))).toBe(true))
    expect(press('Delete account').disabled).toBe(true)
    await typeInto('Ben@Example.test')
    await vi.waitFor(() => expect(press('Delete account').disabled).toBe(false))
    press('Delete account').click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(await posts(app, `/api/admin/accounts/${ben.id}/deletion`)[0]!.json()).toEqual({ email: 'Ben@Example.test' })
    await vi.waitFor(() => expect(findMenuButton(app.root, `Actions for ${ben.email}`)).toBeFalsy())
    expect(app.where().path).toBe('/admin/accounts')
    expect(JSON.parse(localStorage.getItem('kf-last-sign-in')!).accountId).toBe(ana.id)
  })

  it('signs an admin out after deleting their own account from the row', async () => {
    const app = await openAdminPage({
      [`POST /api/admin/accounts/${ana.id}/deletion`]: () => new Response(null, { status: 204 }),
      'POST /api/auth/sign-out': () => makeProblemResponse(401, 'unauthorised', 'Sign in.'),
    })

    await chooseFromMenu(findMenuButton(app.root, `Actions for ${ana.email}`)!, 'Delete account')
    await vi.waitFor(() => expect(app.requests.some((r) => r.url.endsWith(`/api/admin/accounts/${ana.id}/deletion`))).toBe(true))
    await typeInto(ana.email)
    await vi.waitFor(() => expect(press('Delete account').disabled).toBe(false))
    press('Delete account').click()

    await vi.waitFor(() => expect(app.where().name).toBe('sign-in'))
  })

  it('words the Activity entry', () => {
    expect(describeAction('account-deleted')).toBe('Deleted account')
  })
})
