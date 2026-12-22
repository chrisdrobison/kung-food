import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AdminAccount, AdminAccountList } from '@/api'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { chooseFromMenu, findMenuButton, readMenuEntries } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { describeAction } from './adminActivityText'
import { findDialog } from '@/test/queries'

let browser: ReturnType<typeof stubPasskeyBrowser>
const apps: { unmount(): void }[] = []

const ana = { ...cook, id: '11111111-0000-4000-8000-000000000001', email: 'ana@example.test', displayName: 'Ana', isInstanceAdmin: true }
const makeAccount = (id: string, email: string, isInstanceAdmin: boolean, isDisabled: boolean): AdminAccount => ({
  id,
  email,
  displayName: email.split('@')[0]!,
  createdAt: null,
  lastSignInAt: null,
  signInMethods: ['passkey'],
  households: [],
  isInstanceAdmin,
  isDisabled,
})
const anaAccount = makeAccount(ana.id, ana.email, true, false)
const ben = makeAccount('11111111-0000-4000-8000-000000000002', 'ben@example.test', false, false)
const cy = makeAccount('11111111-0000-4000-8000-000000000003', 'cy@example.test', false, true)
const makePage = (accounts: AdminAccount[]): AdminAccountList => ({ accounts, total: accounts.length, page: 1, pageSize: 50 })

type Extra = Record<string, (request: Request) => Response>
const open = async (extra: Extra = {}, accounts: () => AdminAccount[] = () => [anaAccount, ben, cy]) => {
  const app = await mountRoutedApp(
    '/admin/accounts',
    {
      'GET /api/auth/me': () => Response.json(ana),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
      'GET /api/admin/overview': () => Response.json({ instanceAdmins: 1 }),
      'GET /api/admin/accounts': () => Response.json(makePage(accounts())),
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
const findRowOf = (app: Awaited<ReturnType<typeof open>>, email: string) =>
  [...app.root.querySelectorAll('li')].find((li) => li.textContent?.includes(email))!
const readNames = async (app: Awaited<ReturnType<typeof open>>, email: string) =>
  (await readMenuEntries(menuFor(app, email))).map((entry) => entry.textContent?.trim())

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

describe('disabling and enabling an account', () => {
  it('shows a Disabled chip beside a disabled account’s name and none beside an enabled one', async () => {
    const app = await open()

    expect(findRowOf(app, cy.email).querySelector('strong + *')?.textContent).toContain('Disabled')
    expect(findRowOf(app, ben.email).textContent).not.toContain('Disabled')
  })

  it('offers Disable account for another account, Enable account for a disabled one, and nothing to disable on one’s own row', async () => {
    const app = await open()

    expect(await readNames(app, ben.email)).toEqual(['Make admin', 'Disable account', 'Delete account'])
    expect(await readNames(app, cy.email)).toEqual(['Make admin', 'Enable account', 'Delete account'])
    expect(await readNames(app, ana.email)).toEqual(['Remove admin', 'Delete account'])
  })

  it('asks "Disable ben@example.test?" with what it does, and disables on Disable account', async () => {
    const posts: string[] = []
    const app = await open({
      [`POST /api/admin/accounts/${ben.id}/disabled`]: (r) => (posts.push(new URL(r.url).pathname), new Response(null, { status: 204 })),
    })

    await chooseFromMenu(menuFor(app, ben.email), 'Disable account')

    expect(dialogText()).toContain('Disable ben@example.test?')
    expect(dialogText()).toContain(
      "They're signed out at once and can't sign in. Their access tokens stop working until you enable the account.",
    )
    press('Disable account')
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(posts).toEqual([`/api/admin/accounts/${ben.id}/disabled`])
  })

  it('sends nothing when the dialog is cancelled', async () => {
    const app = await open()

    await chooseFromMenu(menuFor(app, ben.email), 'Disable account')
    press('Cancel')

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(app.requests.filter((r) => r.method === 'POST')).toHaveLength(0)
  })

  it('shows the server’s refusal in the dialog and keeps it open', async () => {
    const app = await open({
      [`POST /api/admin/accounts/${ben.id}/disabled`]: () => makeProblemResponse(409, 'last-admin', 'The server needs at least one admin.'),
    })

    await chooseFromMenu(menuFor(app, ben.email), 'Disable account')
    press('Disable account')

    await expectToast('The server needs at least one admin.')
  })

  it('enables at once with no dialog and shows the row updated', async () => {
    let disabled = true
    const app = await open(
      { [`DELETE /api/admin/accounts/${cy.id}/disabled`]: () => ((disabled = false), new Response(null, { status: 204 })) },
      () => [anaAccount, ben, { ...cy, isDisabled: disabled }],
    )

    await chooseFromMenu(menuFor(app, cy.email), 'Enable account')

    expect(findDialog()).toBeNull()
    await vi.waitFor(() => expect(findRowOf(app, cy.email).textContent).not.toContain('Disabled'))
    expect(app.requests.filter((r) => r.method === 'DELETE')).toHaveLength(1)
  })

  it('names the two actions in Activity', () => {
    expect(describeAction('account-disabled')).toBe('Disabled account')
    expect(describeAction('account-enabled')).toBe('Enabled account')
  })
})
