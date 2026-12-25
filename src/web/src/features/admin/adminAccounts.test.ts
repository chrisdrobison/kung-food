import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AdminAccount, AdminAccountList } from '@/api'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { expectToast, pressUndo, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findRequests, readText } from '@/test/queries'
import { pickAvatarTone } from './adminAccountsText'

let browser: ReturnType<typeof stubPasskeyBrowser>
const apps: { unmount(): void }[] = []

const ana: AdminAccount = {
  id: '11111111-0000-4000-8000-000000000001',
  email: 'ana@example.test',
  displayName: 'Ana Hill',
  createdAt: '2026-09-03T12:00:00Z',
  lastSignInAt: '2026-12-24T12:00:00Z',
  signInMethods: ['passkey'],
  households: [{ id: 'a0000000-0000-4000-8000-000000000001', name: 'Hill house', role: 'Owner' }],
  isInstanceAdmin: true,
  isDisabled: false,
}
const ben: AdminAccount = {
  id: '11111111-0000-4000-8000-000000000002',
  email: 'ben@example.test',
  displayName: 'Ben Ortiz',
  createdAt: null,
  lastSignInAt: null,
  signInMethods: ['password', 'google'],
  households: [
    { id: 'a0000000-0000-4000-8000-000000000002', name: 'Robison kitchen', role: 'Owner' },
    { id: 'a0000000-0000-4000-8000-000000000001', name: 'Hill house', role: 'Member' },
  ],
  isInstanceAdmin: false,
  isDisabled: false,
}

const signedInAs = { ...cook, id: ana.id, email: ana.email, displayName: 'Ana', isInstanceAdmin: true }
type Extra = Record<string, (request: Request) => Response>

async function open(path = '/admin/accounts', accounts: () => AdminAccount[] = () => [ana, ben], extra: Extra = {}) {
  const app = await mountRoutedApp(
    path,
    {
      'GET /api/auth/me': () => Response.json(signedInAs),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
      'GET /api/admin/accounts': () => Response.json({ accounts: accounts(), total: accounts().length, page: 1, pageSize: 50 } satisfies AdminAccountList),
      ...extra,
    },
    true,
  )
  apps.push(app)
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const findRows = (app: Mounted) => [...app.root.querySelectorAll<HTMLElement>('[data-account]')]
const findPanel = () => document.body.querySelector<HTMLElement>('[data-account-panel]')?.closest<HTMLElement>('[role="dialog"]') ?? null
const findButton = (label: string) => [...(findPanel()?.querySelectorAll('button') ?? [])].find((b) => readText(b) === label)
const sent = (app: Mounted) => app.requests.filter((r) => r.method !== 'GET')

async function openPanel(app: Mounted, row: number) {
  findRows(app)[row]!.click()
  await vi.waitFor(() => expect(findPanel()).not.toBeNull())
}

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date('2026-12-24T18:00:00Z'))
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  apps.splice(0).forEach((app) => app.unmount())
  browser.restore()
  vi.useRealTimers()
  vi.unstubAllGlobals()
})

describe('the Accounts list', () => {
  it('shows initials, name with Admin or Disabled, email, households and when they signed in', async () => {
    const app = await open('/admin/accounts', () => [ana, { ...ben, isDisabled: true }])

    expect(readText(app.root)).toContain('2 accounts')
    const [first, second] = findRows(app)
    expect(readText(first)).toBe('AHAna HillAdminana@example.testHill houseSigned in today')
    expect(readText(second)).toBe('BOBen OrtizDisabledben@example.testRobison kitchen, Hill houseSign-in not recorded')
  })

  it('gives an account the same initials colour every time, one of six', () => {
    expect(pickAvatarTone(ana.id)).toBe(pickAvatarTone(ana.id))
    expect([ana.id, ben.id].map(pickAvatarTone).every((tone) => tone >= 0 && tone < 6)).toBe(true)
  })

  it('searches by what is typed and asks for the first page', async () => {
    const app = await open('/admin/accounts?page=2')

    app.type(app.input('Search a name or email'), ' ana ')
    app.input('Search a name or email').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))
    await app.settle()

    expect(app.where().query).toEqual({ search: 'ana' })
    expect(new URL(findRequests(app, 'GET', '/api/admin/accounts').at(-1)!.url).search).toBe('?search=ana&page=1')
  })

  it('pages with Previous and Next', async () => {
    const app = await open('/admin/accounts', undefined, {
      'GET /api/admin/accounts': () => Response.json({ accounts: [ana], total: 51, page: 1, pageSize: 50 }),
    })

    const pager = app.root.querySelector<HTMLElement>('nav[aria-label="Pages"]')!
    expect(readText(pager)).toContain('Page 1 of 2')
    ;[...pager.querySelectorAll<HTMLElement>('a, button')].find((el) => readText(el) === 'Next')!.click()
    await app.settle()

    expect(app.where().query).toEqual({ page: '2' })
  })

  it('says what no account matches, and that the list could not be loaded', async () => {
    const none = await open('/admin/accounts?search=zed', () => [])
    expect(readText(none.root)).toContain('No accounts match “zed”.')

    const broken = await open('/admin/accounts', undefined, { 'GET /api/admin/accounts': () => makeProblemResponse(500, 'server-error', 'Broken.') })
    expect(readText(broken.root)).toContain('Could not load the accounts.')
  })
})

describe('the account panel', () => {
  it('shows the households with the role, how they sign in, the last sign-in with its time and when they joined', async () => {
    const app = await open()

    await openPanel(app, 1)

    expect(app.where().query).toEqual({ open: ben.id })
    expect(findRows(app)[1]!.getAttribute('aria-current')).toBe('true')
    const words = readText(findPanel())
    expect(words).toContain('Signs in withPassword, Google')
    expect(words).toContain('Last sign-inNot recorded')
    expect(words).toContain('JoinedNot recorded')
    const links = [...findPanel()!.querySelectorAll('a')]
    expect(links.map((a) => readText(a))).toEqual(['Robison kitchen, owner', 'Hill house, member'])
    expect(links[0]!.getAttribute('href')).toBe('/admin/households?open=a0000000-0000-4000-8000-000000000002')
  })

  it('gives the last sign-in its time', async () => {
    const app = await open()

    await openPanel(app, 0)

    expect(readText(findPanel())).toMatch(/Last sign-inToday, \d{2}:00/)
    expect(readText(findPanel())).toContain('Joined3 September 2026')
  })

  it('leaves an address naming an account that is not in the list', async () => {
    const app = await open('/admin/accounts?open=gone')

    await vi.waitFor(() => expect(app.where().query).toEqual({}))
    expect(findPanel()).toBeNull()
  })

  it('offers no Disable on one’s own account', async () => {
    const app = await open()

    await openPanel(app, 0)

    expect(findButton('Remove admin')).toBeDefined()
    expect(findButton('Disable')).toBeUndefined()
    expect(findButton('Delete')).toBeDefined()
  })

  it('disables on one press with focus on Enable, and Undo enables', async () => {
    let disabled = false
    const app = await open('/admin/accounts', () => [ana, { ...ben, isDisabled: disabled }], {
      [`POST /api/admin/accounts/${ben.id}/disabled`]: () => ((disabled = true), new Response(null, { status: 204 })),
      [`DELETE /api/admin/accounts/${ben.id}/disabled`]: () => ((disabled = false), new Response(null, { status: 204 })),
    })
    await openPanel(app, 1)
    findButton('Disable')!.focus()

    findButton('Disable')!.click()

    await vi.waitFor(() => expect(findButton('Enable')).toBeDefined())
    expect(document.activeElement).toBe(findButton('Enable'))
    expect(readText(findRows(app)[1])).toContain('Disabled')
    await expectToast("Ben Ortiz can't sign in.")

    await pressUndo()

    await vi.waitFor(() => expect(findButton('Disable')).toBeDefined())
    expect(sent(app).map((r) => r.method)).toEqual(['POST', 'DELETE'])
  })

  it('shows the server’s refusal to disable the last admin', async () => {
    const app = await open('/admin/accounts', undefined, {
      [`POST /api/admin/accounts/${ben.id}/disabled`]: () => makeProblemResponse(409, 'last-admin', 'The server needs at least one admin.'),
    })
    await openPanel(app, 1)

    findButton('Disable')!.click()

    await expectToast('The server needs at least one admin.')
  })

  it('enables on one press and says so', async () => {
    let disabled = true
    const app = await open('/admin/accounts', () => [ana, { ...ben, isDisabled: disabled }], {
      [`DELETE /api/admin/accounts/${ben.id}/disabled`]: () => ((disabled = false), new Response(null, { status: 204 })),
    })
    await openPanel(app, 1)

    findButton('Enable')!.click()

    await expectToast('Ben Ortiz can sign in again.')
    expect(findButton('Disable')).toBeDefined()
  })

  it('asks for the email before deleting, then takes the panel and the row away', async () => {
    let gone = false
    const app = await open('/admin/accounts', () => (gone ? [ana] : [ana, ben]), {
      [`GET /api/admin/accounts/${ben.id}/deletion`]: () => Response.json({ households: [] }),
      [`POST /api/admin/accounts/${ben.id}/deletion`]: () => ((gone = true), new Response(null, { status: 204 })),
    })
    await openPanel(app, 1)
    findButton('Delete')!.click()
    await vi.waitFor(() => expect(readText(document.body)).toContain('Delete ben@example.test?'))
    const sure = () => [...document.body.querySelectorAll('button')].find((b) => readText(b) === 'Delete account')!
    app.type(document.body.querySelector<HTMLInputElement>('input[name="confirm-email"]')!, ben.email)
    await vi.waitFor(() => expect(sure().disabled).toBe(false))

    sure().click()

    await vi.waitFor(() => expect(findRows(app)).toHaveLength(1))
    await vi.waitFor(() => expect(app.where().query).toEqual({}))
  })
})

const cy: AdminAccount = { ...ben, id: '11111111-0000-4000-8000-000000000003', email: 'cy@example.test', displayName: 'Cy Dunn' }
const findUndo = () => [...document.body.querySelectorAll('button')].find((b) => readText(b) === 'Undo')

describe('what the account panel leaves behind', () => {
  it('closes its admin dialog with Back, and does not show it for the next account', async () => {
    const app = await open('/admin/accounts', () => [ana, ben, cy])
    await openPanel(app, 1)
    findButton('Make admin')!.click()
    await vi.waitFor(() => expect(readText(document.body)).toContain('Make ben@example.test an admin?'))

    app.router.back()
    await app.settle()

    await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"], [role="alertdialog"]')).toBeNull())
    expect(document.body.style.pointerEvents).not.toBe('none')
    expect(document.body.style.overflow).not.toBe('hidden')
    expect(app.root.closest('[aria-hidden="true"], [inert]')).toBeNull()
    await openPanel(app, 2)
    expect(readText(document.body)).not.toContain('Make cy@example.test an admin?')
  })

  it('stays open on Back to the page it was opened on', async () => {
    const app = await open('/admin/accounts', undefined, {
      'GET /api/admin/accounts': (request) => {
        const page = Number(new URL(request.url).searchParams.get('page'))
        return Response.json({ accounts: [page === 2 ? cy : ben], total: 51, page, pageSize: 50 })
      },
    })
    await openPanel(app, 0)
    ;[...app.root.querySelectorAll<HTMLElement>('nav[aria-label="Pages"] a')].find((el) => readText(el) === 'Next')!.click()
    await vi.waitFor(() => expect(readText(findRows(app)[0])).toContain('Cy Dunn'))

    app.router.back()
    await vi.waitFor(() => expect(readText(findRows(app)[0])).toContain('Ben Ortiz'))
    await app.settle()

    expect(app.where().query).toEqual({ open: ben.id })
    await vi.waitFor(() => expect(readText(findPanel())).toContain('Ben Ortiz'))
  })
})

describe('the Undo of a disabled account', () => {
  async function disableBen() {
    let disabled = false
    const app = await open('/admin/accounts', () => [ana, { ...ben, isDisabled: disabled }], {
      [`POST /api/admin/accounts/${ben.id}/disabled`]: () => ((disabled = true), new Response(null, { status: 204 })),
      [`DELETE /api/admin/accounts/${ben.id}/disabled`]: () => ((disabled = false), new Response(null, { status: 204 })),
    })
    await openPanel(app, 1)
    findButton('Disable')!.click()
    await vi.waitFor(() => expect(findUndo()).toBeDefined())
    return app
  }

  it('goes when Enable is pressed', async () => {
    await disableBen()

    findButton('Enable')!.click()

    await expectToast('Ben Ortiz can sign in again.')
    expect(findUndo()).toBeUndefined()
  })

  it('goes on leaving Accounts', async () => {
    const app = await disableBen()

    await app.router.push('/admin/limits')
    await app.settle()

    await vi.waitFor(() => expect(findUndo()).toBeUndefined())
  })
})

const searchBox = (app: Mounted) => app.input('Search a name or email')
const listSearches = (app: Mounted) => findRequests(app, 'GET', '/api/admin/accounts').map((r) => new URL(r.url).searchParams.get('search') ?? '')
function typeAndEnter(app: Mounted, value: string) {
  app.type(searchBox(app), value)
  searchBox(app).dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))
}

describe('the search box', () => {
  it('searches by itself after a pause in typing', async () => {
    const app = await open()

    app.type(searchBox(app), 'ben')

    await vi.waitFor(() => expect(app.where().query).toEqual({ search: 'ben' }), 2000)
    expect(listSearches(app).at(-1)).toBe('ben')
  })

  it('is filled again by Back', async () => {
    const app = await open()
    typeAndEnter(app, 'ana')
    await app.settle()
    typeAndEnter(app, 'ben')
    await app.settle()

    app.router.back()
    await app.settle()

    expect(searchBox(app).value).toBe('ana')
  })

  it('searches for everyone again when cleared', async () => {
    const app = await open('/admin/accounts?search=ben')

    app.root.querySelector<HTMLButtonElement>('button[aria-label="Clear the search box"]')!.click()
    await app.settle()

    expect(app.where().query).toEqual({})
    expect(listSearches(app).at(-1)).toBe('')
  })
})

describe('the list behind the panel', () => {
  it('is not read again to open, move or close it', async () => {
    const app = await open()
    await openPanel(app, 1)
    findRows(app)[0]!.click()
    await app.settle()
    findButton('Done')!.click()
    await app.settle()

    expect(findRequests(app, 'GET', '/api/admin/accounts')).toHaveLength(1)
  })
})

describe('a disable still running, or not read again', () => {
  it('names the account when it is refused after its panel moved on, which works on its own', async () => {
    let release = () => {}
    const passed = new Promise<void>((resolve) => (release = resolve))
    const app = await open('/admin/accounts', () => [ana, ben, cy], {
      [`POST /api/admin/accounts/${ben.id}/disabled`]: (async () => (await passed, makeProblemResponse(409, 'x', 'Not that one.'))) as unknown as () => Response,
      [`POST /api/admin/accounts/${cy.id}/disabled`]: () => new Response(null, { status: 204 }),
    })
    await openPanel(app, 1)
    findButton('Disable')!.click()
    await app.settle()
    findRows(app)[2]!.click()
    await vi.waitFor(() => expect(readText(findPanel())).toContain('Cy Dunn'))

    findButton('Disable')!.click()
    await expectToast("Cy Dunn can't sign in.")
    release()

    await vi.waitFor(() => expect(readToasts()).toContain('Ben Ortiz: Not that one.'))
  })

  it('says so when the list cannot be read after Disable, and still offers Undo', async () => {
    let changed = false
    const app = await open('/admin/accounts', undefined, {
      'GET /api/admin/accounts': () =>
        changed ? makeProblemResponse(500, 'server-error', 'Broken.') : Response.json({ accounts: [ana, ben], total: 2, page: 1, pageSize: 50 }),
      [`POST /api/admin/accounts/${ben.id}/disabled`]: () => ((changed = true), new Response(null, { status: 204 })),
    })
    await openPanel(app, 1)

    findButton('Disable')!.click()

    await vi.waitFor(() => expect(readToasts()).toEqual(['Saved, but it could not be read again. Reload the page.', expect.stringContaining("Ben Ortiz can't sign in.")]))
    expect(findUndo()).toBeDefined()
  })
})

describe('an Undo and another account', () => {
  async function disableBen(extra: Extra = {}) {
    let disabled = false
    let gone = false
    let cyDisabled = true
    const app = await open('/admin/accounts', () => [ana, ...(gone ? [] : [{ ...ben, isDisabled: disabled }]), { ...cy, isDisabled: cyDisabled }], {
      [`POST /api/admin/accounts/${ben.id}/disabled`]: () => ((disabled = true), new Response(null, { status: 204 })),
      [`DELETE /api/admin/accounts/${cy.id}/disabled`]: () => ((cyDisabled = false), new Response(null, { status: 204 })),
      [`GET /api/admin/accounts/${ben.id}/deletion`]: () => Response.json({ households: [] }),
      [`POST /api/admin/accounts/${ben.id}/deletion`]: () => ((gone = true), new Response(null, { status: 204 })),
      ...extra,
    })
    await openPanel(app, 1)
    findButton('Disable')!.click()
    await vi.waitFor(() => expect(findUndo()).toBeDefined())
    return app
  }

  it('keeps the Undo when Enable is pressed on the other', async () => {
    const app = await disableBen()
    findRows(app)[2]!.click()
    await vi.waitFor(() => expect(readText(findPanel())).toContain('Cy Dunn'))

    findButton('Enable')!.click()
    await vi.waitFor(() => expect(findButton('Disable')).toBeDefined())
    await app.settle()

    expect(findUndo()).toBeDefined()
  })

  it('takes the Undo away once that account is deleted', async () => {
    const app = await disableBen()
    findButton('Delete')!.click()
    await vi.waitFor(() => expect(readText(document.body)).toContain('Delete ben@example.test?'))
    app.type(document.body.querySelector<HTMLInputElement>('input[name="confirm-email"]')!, ben.email)
    const sure = () => [...document.body.querySelectorAll('button')].find((b) => readText(b) === 'Delete account')!
    await vi.waitFor(() => expect(sure().disabled).toBe(false))

    sure().click()

    await vi.waitFor(() => expect(findRows(app)).toHaveLength(2))
    await vi.waitFor(() => expect(findUndo()).toBeUndefined())
  })
})
