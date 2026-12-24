import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { stubViewport } from '@/test/viewport'

let browser: ReturnType<typeof stubPasskeyBrowser>

const ana = { ...cook, displayName: 'Ana', isInstanceAdmin: true }
const ben = { ...cook, displayName: 'Ben', isInstanceAdmin: false }

const buildSignedInRoutes = (account: object) => ({
  'GET /api/auth/me': () => Response.json(account),
  'GET /api/auth/providers': () => Response.json({ google: false }),
  'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
  'GET /api/admin/overview': () => Response.json({
    accounts: 12,
    disabledAccounts: 0,
    instanceAdmins: 1,
    households: 5,
    suspendedHouseholds: 0,
    signUpMode: 'open',
    openSignUpInvites: 0,
    storageUsedBytes: 0,
    spendUsd: 3,
    spendMonthStart: '2026-12-01T00:00:00Z',
    modelCeilingUsd: null,
    storageCheck: null,
    modelCeilingUse: 'fine',
    householdsToCheck: [],
    householdsToCheckTotal: 0,
  }),
  'GET /api/admin/activity': () => Response.json({ entries: [], total: 0, page: 1, pageSize: 50 }),
})

const findAllAdminLinks = (root: HTMLElement) =>
  [...root.querySelectorAll<HTMLAnchorElement>('a')].filter((a) => a.getAttribute('href') === '/admin')
const sideBar = (root: HTMLElement) => root.querySelector<HTMLElement>('nav[aria-label="Main"]')!

const apps: { unmount(): void }[] = []

async function open(...args: Parameters<typeof mountRoutedApp>) {
  const app = await mountRoutedApp(...args)
  apps.push(app)
  return app
}

beforeEach(() => {
  localStorage.clear()
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  apps.splice(0).forEach((app) => app.unmount())
  browser.restore()
})

describe('the Admin link', () => {
  it('is in the desktop sidebar for an instance admin, above their account link', async () => {
    stubViewport(1280)
    const app = await open('/recipes', buildSignedInRoutes(ana), true)

    const links = [...sideBar(app.root).querySelectorAll('a')]
    const admin = links.find((a) => a.getAttribute('href') === '/admin')!
    expect(admin.textContent?.trim()).toBe('Admin')
    expect(admin.querySelector('[class*="lucide"], svg')).not.toBeNull()
    expect(links.indexOf(admin)).toBe(links.findIndex((a) => a.getAttribute('href') === '/account') - 1)
  })

  it('is not in the sidebar for anyone else', async () => {
    stubViewport(1280)
    const app = await open('/recipes', buildSignedInRoutes(ben), true)

    expect(findAllAdminLinks(app.root)).toHaveLength(0)
  })

  it.each([
    ['desktop', 1280],
    ['phone', 390],
  ])('is on the account page on %s for an instance admin', async (_name, width) => {
    stubViewport(width)
    const app = await open('/account', buildSignedInRoutes(ana), true)

    expect(findAllAdminLinks(app.root.querySelector('main')!)).toHaveLength(1)
  })

  it('is not on the account page for anyone else', async () => {
    stubViewport(390)
    const app = await open('/account', buildSignedInRoutes(ben), true)

    expect(findAllAdminLinks(app.root)).toHaveLength(0)
  })

  it('is not in the phone tab bar', async () => {
    stubViewport(390)
    const app = await open('/recipes', buildSignedInRoutes(ana), true)

    expect(findAllAdminLinks(sideBar(app.root))).toHaveLength(0)
  })
})

describe('the admin route', () => {
  it('opens the admin layout and Overview for an instance admin, with no app navigation', async () => {
    stubViewport(1280)
    const app = await open('/admin', buildSignedInRoutes(ana), true)

    expect(app.where().path).toBe('/admin')
    expect(app.root.querySelector('h1')?.textContent).toBe('Overview')
    const navigation = app.root.querySelector('nav[aria-label="Admin"]')!
    expect([...navigation.querySelectorAll('a')].map((a) => a.textContent?.trim())).toEqual(['Overview', 'Households', 'Accounts', 'Sign-ups', 'Limits', 'Activity', 'Back to Kung Food'])
    expect(navigation.textContent).toContain(window.location.host)
    expect(navigation.querySelector('a[aria-current="page"]')?.textContent?.trim()).toBe('Overview')
    expect(app.root.textContent).not.toContain('Cookbooks')
  })

  it('has a top bar and five tabs on a phone, with Overview current on the Activity page too', async () => {
    stubViewport(390)
    const app = await open('/admin/activity', buildSignedInRoutes(ana), true)

    expect(app.root.querySelector('header')?.textContent).toContain('Admin')
    expect(app.root.querySelector('header a')?.textContent).toBe('Back to Kung Food')
    const tabs = [...app.root.querySelectorAll('nav[aria-label="Admin"] a')]
    expect(tabs.map((a) => a.textContent?.trim())).toEqual(['Overview', 'Households', 'Accounts', 'Sign-ups', 'Limits'])
    expect(tabs.map((a) => a.getAttribute('aria-current'))).toEqual(['page', null, null, null, null])
  })

  it('is blue while an admin page is open, and green again after leaving', async () => {
    stubViewport(1280)
    const app = await open('/admin', buildSignedInRoutes(ana), true)
    expect(document.documentElement.classList.contains('kf-admin')).toBe(true)

    await app.router.push('/account')
    await app.settle()

    expect(document.documentElement.classList.contains('kf-admin')).toBe(false)
  })

  it('colours the browser’s bar as the admin bar, and puts it back on leaving', async () => {
    stubViewport(390)
    document.head.innerHTML = '<meta name="theme-color" content="#173f30"><style>.kf-admin { --kf-bar: #17344e; }</style>'
    const meta = document.head.querySelector('meta')!
    const app = await open('/admin', buildSignedInRoutes(ana), true)
    expect(meta.content).toBe('#17344e')

    await app.router.push('/account')
    await app.settle()

    expect(meta.content).toBe('#173f30')
    document.head.innerHTML = ''
  })

  it.each([
    ['/admin', true],
    ['/recipes', false],
  ])('keeps a deletion notice on %s clear of the admin side bar: %s', async (path, padded) => {
    stubViewport(1280)
    const app = await open(path, {
      ...buildSignedInRoutes(ana),
      'GET /api/households/deletion-notices': () => Response.json([{ id: 'n1', householdName: 'Pine', deletedBy: 'Sam', deletedAt: '2026-12-20T09:00:00Z' }]),
    }, true)
    await vi.waitFor(() => expect(app.root.querySelector('[data-household-deletion-notices]')).not.toBeNull())

    const notices = app.root.querySelector('[data-household-deletion-notices]')!
    expect(notices.closest('.lg\\:pl-58') !== null).toBe(padded)
    expect(notices.parentElement!.classList.contains('xl:pr-(--kf-panel-room,0px)')).toBe(padded)
  })

  it('skips to the content past the admin navigation', async () => {
    stubViewport(1280)
    const app = await open('/admin', buildSignedInRoutes(ana), true)

    ;[...app.root.querySelectorAll('a')].find((a) => a.textContent?.trim() === 'Skip to content')!.click()

    const focused = document.activeElement!
    expect(focused.querySelector('h1')?.textContent).toBe('Overview')
    expect(focused.querySelector('nav')).toBeNull()
  })

  it('shows the not-found page at the same address for someone who is not an instance admin', async () => {
    stubViewport(1280)
    const app = await open('/admin', buildSignedInRoutes(ben), true)

    expect(app.where().fullPath).toBe('/admin')
    expect(app.root.textContent).toContain('Page not found.')
    expect(app.root.textContent).not.toContain('Back to Kung Food')
    const home = [...app.root.querySelectorAll('a')].find((a) => a.textContent?.includes('Back to recipes'))
    expect(home?.getAttribute('href')).toBe('/recipes')
    expect(app.requests.some((r) => new URL(r.url).pathname === '/api/admin/overview')).toBe(false)
  })

  it('shows the not-found page for a path nothing serves', async () => {
    stubViewport(1280)
    const app = await open('/no/such/page', buildSignedInRoutes(ben), true)

    expect(app.where().fullPath).toBe('/no/such/page')
    expect(app.root.textContent).toContain('Page not found.')
  })

  it('asks a signed-out visitor to sign in first', async () => {
    stubViewport(1280)
    const app = await open('/admin', { 'GET /api/auth/me': () => makeProblemResponse(401, 'unauthorised', 'Sign in.') })

    expect(app.where().name).toBe('sign-in')
    expect(app.where().query.redirect).toBe('/admin')
  })
})
