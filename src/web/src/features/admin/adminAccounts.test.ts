import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import type { AdminAccount, AdminAccountList } from '@/api'
import { cook, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

let browser: ReturnType<typeof stubPasskeyBrowser>
const apps: { unmount(): void }[] = []

const ana: AdminAccount = {
  id: '11111111-0000-4000-8000-000000000001',
  email: 'ana@example.test',
  displayName: 'Ana Hill',
  createdAt: '2026-12-01T12:00:00Z',
  lastSignInAt: '2026-12-18T12:30:00Z',
  signInMethods: ['passkey'],
  households: [{ id: 'a0000000-0000-4000-8000-000000000001', name: 'Hill house', role: 'Owner' }],
  isInstanceAdmin: true,
  isDisabled: false,
}
const ben: AdminAccount = {
  id: '11111111-0000-4000-8000-000000000002',
  email: 'ben@example.test',
  displayName: 'Ben Ortiz',
  createdAt: '2026-11-20T12:00:00Z',
  lastSignInAt: null,
  signInMethods: ['passkey', 'password', 'google'],
  households: [
    { id: 'a0000000-0000-4000-8000-000000000002', name: 'Robison kitchen', role: 'Owner' },
    { id: 'a0000000-0000-4000-8000-000000000001', name: 'Hill house', role: 'Member' },
  ],
  isInstanceAdmin: false,
  isDisabled: false,
}
const cy: AdminAccount = {
  id: '11111111-0000-4000-8000-000000000003',
  email: 'cy@example.test',
  displayName: 'Cy Park',
  createdAt: null,
  lastSignInAt: null,
  signInMethods: ['password'],
  households: [],
  isInstanceAdmin: false,
  isDisabled: false,
}

const makePage = (accounts: AdminAccount[], total = accounts.length, number = 1): AdminAccountList => ({ accounts, total, page: number, pageSize: 50 })

const admin = { ...cook, displayName: 'Ana', isInstanceAdmin: true }

const signedIn = (accounts: (request: Request) => Response) => ({
  'GET /api/auth/me': () => Response.json(admin),
  'GET /api/auth/providers': () => Response.json({ google: false }),
  'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
  'GET /api/admin/overview': () => Response.json({ instanceAdmins: 1 }),
  'GET /api/admin/accounts': accounts,
})

async function open(path: string, accounts: (request: Request) => Response) {
  const app = await mountRoutedApp(path, signedIn(accounts), true)
  apps.push(app)
  return app
}

const findAskedRequests = (app: Awaited<ReturnType<typeof open>>) =>
  app.requests.filter((r) => new URL(r.url).pathname === '/api/admin/accounts').map((r) => new URL(r.url).searchParams.toString())

const blocks = (root: HTMLElement) => [...root.querySelectorAll('main li, li')].filter((li) => li.querySelector('dl'))
const value = (block: Element, label: string) => readText([...block.querySelectorAll('dt')].find((dt) => dt.textContent === label)?.nextElementSibling)

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  apps.splice(0).forEach((app) => app.unmount())
  browser.restore()
})

describe('the Accounts page', () => {
  it('lists each account as a block with its name, Admin chip, email and four labelled values', async () => {
    const app = await open('/admin/accounts', () => Response.json(makePage([ana, ben, cy])))

    expect(app.root.querySelector('h1')?.textContent).toBe('Accounts')
    expect(readText([...app.root.querySelectorAll('p')].find((p) => /accounts?$/.test(p.textContent ?? '')))).toBe('3 accounts')
    const [first, second] = blocks(app.root)
    expect(readText(first!.querySelector('strong'))).toBe('Ana Hill')
    expect(readText(first)).toContain('Admin')
    expect(readText(first)).toContain('ana@example.test')
    expect(value(first!, 'Joined')).toBe('1 December 2026')
    expect(value(first!, 'Last sign-in')).toMatch(/^18 December 2026 (at )?\d{2}:\d{2}$/)
    expect(value(first!, 'Signs in with')).toBe('Passkey')
    expect(value(first!, 'Households')).toBe('Hill house (Owner)')
    expect(readText(second)).not.toContain('Admin')
    expect(value(second!, 'Signs in with')).toBe('Passkey, Password, Google')
    expect(value(second!, 'Households')).toBe('Robison kitchen (Owner), Hill house (Member)')
  })

  it('reads "Not recorded" for an unknown date and "None" for no households', async () => {
    const app = await open('/admin/accounts', () => Response.json(makePage([cy])))

    const [block] = blocks(app.root)
    expect(value(block!, 'Joined')).toBe('Not recorded')
    expect(value(block!, 'Last sign-in')).toBe('Not recorded')
    expect(value(block!, 'Households')).toBe('None')
  })

  it('counts one account in the singular and has no pager for a single page', async () => {
    const app = await open('/admin/accounts', () => Response.json(makePage([ana])))

    expect(app.root.textContent).toContain('1 account')
    expect(app.root.textContent).not.toContain('1 accounts')
    expect(app.root.querySelector('nav[aria-label="Pages"]')).toBeNull()
  })

  it('has Accounts current in the admin navigation', async () => {
    const app = await open('/admin/accounts', () => Response.json(makePage([ana])))

    const links = [...app.root.querySelectorAll<HTMLAnchorElement>('nav[aria-label="Admin"] a')]
    expect(links.map((a) => readText(a))).toEqual(['Overview', 'Accounts', 'Households', 'Sign-ups', 'Settings', 'Activity'])
    expect(links.map((a) => a.getAttribute('aria-current'))).toEqual([null, 'page', null, null, null, null])
  })

  it('searches by what is typed, puts it in the address and asks for the first page', async () => {
    const app = await open('/admin/accounts?page=2', () => Response.json(makePage([ana], 1)))

    app.type(app.input('Search by email or name'), ' ana ')
    app.input('Search by email or name').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))
    await app.settle()

    expect(app.where().query).toEqual({ search: 'ana' })
    expect(findAskedRequests(app).at(-1)).toBe('search=ana&page=1')
  })

  it('shows what no account matches', async () => {
    const app = await open('/admin/accounts?search=zed', () => Response.json(makePage([], 0)))

    expect(app.root.textContent).toContain('No accounts match “zed”.')
    expect(app.root.textContent).not.toContain('0 accounts')
  })

  it('reads the search and the page from the address and fills the search box', async () => {
    const app = await open('/admin/accounts?search=ana&page=2', () => Response.json(makePage([ben], 51, 2)))

    expect(findAskedRequests(app)).toEqual(['search=ana&page=2'])
    expect(app.input('Search by email or name').value).toBe('ana')
    expect(app.root.textContent).toContain('51 accounts')
    expect(app.root.textContent).toContain('Page 2 of 2')
  })

  it('pages with Previous and Next, which are disabled at the ends, and Back returns to the page before', async () => {
    const app = await open('/admin/accounts', (request) =>
      Response.json(new URL(request.url).searchParams.get('page') === '2' ? makePage([ben], 51, 2) : makePage([ana], 51, 1)),
    )
    const pager = () => app.root.querySelector<HTMLElement>('nav[aria-label="Pages"]')!
    const control = (label: string) => [...pager().querySelectorAll<HTMLElement>('a, button')].find((el) => readText(el) === label)!
    expect(readText(pager())).toContain('Page 1 of 2')
    expect(control('Previous').hasAttribute('href')).toBe(false)

    control('Next').click()
    await app.settle()

    expect(app.where().query).toEqual({ page: '2' })
    expect(readText(pager())).toContain('Page 2 of 2')
    expect(readText(blocks(app.root)[0]!.querySelector('strong'))).toBe('Ben Ortiz')
    expect(control('Next').hasAttribute('href')).toBe(false)

    app.router.back()
    await app.settle()

    expect(app.where().query).toEqual({})
    expect(readText(pager())).toContain('Page 1 of 2')
  })

  it('says it could not load the accounts, without a list', async () => {
    const app = await open('/admin/accounts', () => Response.json({ title: 'Broken' }, { status: 500 }))

    expect(app.root.textContent).toContain('Could not load the accounts.')
    expect(blocks(app.root)).toHaveLength(0)
  })
})
