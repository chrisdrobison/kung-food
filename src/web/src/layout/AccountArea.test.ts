import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'
import { startTheme } from '@/ui/theme'
import { expectToast } from '@/test/toasts'

let browser: ReturnType<typeof stubPasskeyBrowser>

const throwOfflineError = (): Response => {
  throw new TypeError('Failed to fetch')
}

const casey = { ...cook, displayName: 'Casey Cook' }
const buildSignedInRoutes = (account: object) => ({
  'GET /api/auth/me': () => Response.json(account),
  'GET /api/auth/providers': () => Response.json({ google: false }),
  'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
  'POST /api/auth/sign-out': () => new Response(null, { status: 204 }),
})
const signedIn = buildSignedInRoutes(casey)
/** A suspended household has no Tonight, so it keeps the You tab. */
const buildSuspendedRoutes = (account: object) => ({
  ...buildSignedInRoutes(account),
  'GET /api/households': () => Response.json([{ ...household, suspended: true }]),
})

const nav = (root: HTMLElement) => root.querySelector<HTMLElement>('nav[aria-label="Main"]')!
const accountLink = (root: HTMLElement) => nav(root).querySelector<HTMLAnchorElement>('a[href="/account"]')

beforeEach(() => {
  localStorage.clear()
  document.documentElement.classList.remove('dark')
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  vi.unstubAllGlobals()
  browser.restore()
})

describe('the phone shell', () => {
  it('has five tabs, Tonight first, no You tab and no signed-in block on the page', async () => {
    stubViewport(390)
    const app = await mountRoutedApp('/recipes', signedIn, true)
    const tabs = [...nav(app.root).querySelectorAll('a')]

    expect(tabs.map((a) => a.querySelector('span:last-child')?.textContent?.trim())).toEqual([
      'Tonight',
      'Recipes',
      'Plan',
      'Pantry',
      'Shopping',
    ])
    expect(app.root.querySelector('main')!.textContent).not.toContain('Signed in as')
    expect(app.root.querySelector('main [aria-label="Account"]')).toBeNull()
    expect(app.button('Sign out')).toBeUndefined()
    expect(app.root.querySelector('[aria-label="Theme"]')).toBeNull()
    app.stop()
  })

  it('names the tab with the member, and shows an avatar of initials that is hidden from assistive tech', async () => {
    stubViewport(390)
    const app = await mountRoutedApp('/recipes', buildSuspendedRoutes(casey), true)
    await vi.waitFor(() => expect(accountLink(app.root)).not.toBeNull())
    const tab = accountLink(app.root)!

    expect(tab.getAttribute('aria-label')).toBe('You, Casey Cook')
    const avatar = tab.querySelector('[aria-hidden="true"]')!
    expect(avatar.textContent?.trim()).toBe('CC')
    app.stop()
  })

  it('falls back to a person icon and a plain name when there is no usable display name', async () => {
    stubViewport(390)
    const app = await mountRoutedApp('/recipes', buildSuspendedRoutes({ ...cook, displayName: '  ' }), true)
    await vi.waitFor(() => expect(accountLink(app.root)).not.toBeNull())
    const tab = accountLink(app.root)!

    expect(tab.getAttribute('aria-label')).toBe('Your account')
    expect(tab.querySelector('[aria-hidden="true"]')!.textContent?.trim()).toBe('')
    expect(tab.querySelector('[aria-hidden="true"] [class*="user-round"], [aria-hidden="true"] svg')).not.toBeNull()
    app.stop()
  })

  it('marks the You tab current on the account page and nowhere else', async () => {
    stubViewport(390)
    const app = await mountRoutedApp('/recipes', buildSuspendedRoutes(casey), true)
    await vi.waitFor(() => expect(accountLink(app.root)).not.toBeNull())
    expect(accountLink(app.root)!.hasAttribute('aria-current')).toBe(false)

    accountLink(app.root)!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/account'))
    await app.settle()
    const current = [...nav(app.root).querySelectorAll('[aria-current="page"]')]
    expect(current.map((a) => a.getAttribute('aria-label'))).toEqual(['You, Casey Cook'])
    app.stop()
  })

  it('keeps the You tab current on a child route of the account page', async () => {
    stubViewport(390)
    const app = await mountRoutedApp('/recipes', buildSuspendedRoutes(casey), true)
    app.router.addRoute({ path: '/account/extra', component: { render: () => null } })
    await app.router.push('/account/extra')
    await app.settle()
    await vi.waitFor(() => expect(accountLink(app.root)?.getAttribute('aria-current')).toBe('page'))
    app.stop()
  })
})

describe('the desktop shell', () => {
  it('ends the sidebar with one account link and no sign-out or theme control', async () => {
    stubViewport(1280)
    const app = await mountRoutedApp('/recipes', signedIn, true)
    const bar = nav(app.root)

    const links = [...bar.querySelectorAll<HTMLAnchorElement>('a[href="/account"]')]
    expect(links).toHaveLength(1)
    expect(links[0]!.getAttribute('aria-label')).toBe('Your account, Casey Cook')
    expect(links[0]!.textContent).toContain('Casey Cook')
    expect(links[0]!.querySelector('[aria-hidden="true"]')!.textContent?.trim()).toBe('CC')
    expect(bar.textContent).not.toContain('Signed in as')
    expect(bar.querySelector('button')).toBeNull()
    expect(app.root.querySelector('[aria-label="Theme"]')).toBeNull()
    app.stop()
  })

  it('marks the row current on the account page', async () => {
    stubViewport(1280)
    const app = await mountRoutedApp('/account', signedIn, true)
    expect(accountLink(app.root)!.getAttribute('aria-current')).toBe('page')
    app.stop()
  })
})

describe.each([
  ['desktop', 1280],
  ['phone', 390],
])('signing out and appearance on the %s account page', (_name, width) => {
  it('signs out, lands on sign-in without the app navigation, and keeps protected routes shut', async () => {
    stubViewport(width)
    const app = await mountRoutedApp('/account', signedIn, true)
    app.button('Sign out').click()
    await vi.waitFor(() => expect(app.where().name).toBe('sign-in'))
    await app.settle()

    expect(app.where().query.redirect).toBeUndefined()
    expect(app.root.querySelector('nav[aria-label="Main"]')).toBeNull()
    expect(app.root.textContent).not.toContain('Sign out')
    expect(app.requests.some((r) => r.method === 'POST' && r.url.endsWith('/api/auth/sign-out'))).toBe(true)

    await app.router.push('/recipes')
    expect(app.where().name).toBe('sign-in')
    app.stop()
  })

  it('stays signed in and says why when the sign-out could not be sent', async () => {
    stubViewport(width)
    const app = await mountRoutedApp('/account', { ...signedIn, 'POST /api/auth/sign-out': throwOfflineError }, true)
    app.button('Sign out').click()
    await app.settle()
    await expectToast(/reach Kung Food/)
    expect(app.where().name).toBe('account')
    app.stop()
  })

  it('changes the theme at once and remembers it', async () => {
    stubViewport(width)
    document.documentElement.classList.add('dark')
    startTheme()
    const app = await mountRoutedApp('/account', signedIn, true)
    const light = [...app.root.querySelectorAll<HTMLElement>('[role="radio"]')].find(
      (r) => r.closest('label')?.textContent?.trim() === 'Light',
    )!
    light.click()
    await app.settle()

    expect(document.documentElement.classList.contains('dark')).toBe(false)
    expect(localStorage.getItem('kf-theme')).toBe('light')
    app.stop()
  })
})

describe('the signed-out shell', () => {
  it('shows the sign-in screen alone, with no navigation, You tab or account row', async () => {
    stubViewport(390)
    const app = await mountRoutedApp('/pantry', { 'GET /api/auth/me': () => makeProblemResponse(401, 'unauthorised', 'Sign in.') }, true)
    expect(app.where().name).toBe('sign-in')
    expect(app.root.querySelector('nav')).toBeNull()
    expect(app.root.querySelector('a[href="/account"]')).toBeNull()
    app.stop()
  })
})
