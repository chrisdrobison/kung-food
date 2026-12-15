import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { cook, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { stubViewport } from '@/test/viewport'

let browser: ReturnType<typeof stubPasskeyBrowser>

const signedIn = (methods: object, google = true) => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/auth/providers': () => Response.json({ google }),
  'GET /api/auth/sign-in-methods': () => Response.json(methods),
})

const passkeyOnly = { passkeys: 1, externalLogins: [] }
const withGoogle = { passkeys: 1, externalLogins: [{ provider: 'google', subject: 'sub-1', linkedAt: '2026-12-07T10:00:00Z' }] }

const link = (root: HTMLElement, text: string) =>
  [...root.querySelectorAll('a')].find((a) => a.textContent?.includes(text))

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})
afterEach(() => browser.restore())

describe('account page', () => {
  it('lists the passkeys and offers to link Google, which goes to the server and comes back here', async () => {
    const app = await mountRoutedApp('/account', signedIn(passkeyOnly), true)
    const methods = app.root.querySelector('[aria-labelledby="sign-in-methods"]')!

    expect(app.root.querySelector('h1')?.textContent).toBe('Your account')
    expect(methods.textContent).toContain('1 passkey')
    expect(link(methods as HTMLElement, 'Link Google')?.getAttribute('href')).toBe(
      '/api/auth/google/link?returnUrl=%2Faccount%3Flinked%3Dgoogle',
    )
    app.stop()
  })

  it('shows Google as linked, with nothing left to link', async () => {
    const app = await mountRoutedApp('/account', signedIn(withGoogle), true)
    const methods = app.root.querySelector('[aria-labelledby="sign-in-methods"]')!

    expect(methods.textContent).toContain('Linked')
    expect(link(methods as HTMLElement, 'Link Google')).toBeUndefined()
    app.stop()
  })

  it('says Google is linked after coming back from linking, and moves focus to the message', async () => {
    const app = await mountRoutedApp('/account?linked=google', signedIn(withGoogle), true)
    const status = [...app.root.querySelectorAll<HTMLElement>('[role="status"]')].find((s) =>
      s.textContent?.includes('Google is linked'),
    )!

    expect(status.textContent).toContain('You can now sign in with Google or your passkey.')
    expect(document.activeElement).toBe(status)
    app.stop()
  })

  it('does not claim a link that did not happen', async () => {
    const app = await mountRoutedApp('/account?linked=google', signedIn(passkeyOnly), true)
    expect(app.root.textContent).not.toContain('Google is linked')
    app.stop()
  })

  it('says why linking was refused', async () => {
    const app = await mountRoutedApp('/account?problem=external-login-taken', signedIn(passkeyOnly), true)
    const alert = app.root.querySelector<HTMLElement>('[role="alert"]')!

    expect(alert.textContent).toContain('already linked to another Kung Food account')
    expect(document.activeElement).toBe(alert)
    app.stop()
  })

  it('ignores a problem it does not know', async () => {
    const app = await mountRoutedApp('/account?problem=whatever', signedIn(passkeyOnly), true)
    expect(app.root.querySelector('[role="alert"]')).toBeNull()
    app.stop()
  })

  it('offers no link when the server has no Google', async () => {
    const app = await mountRoutedApp('/account', signedIn(passkeyOnly, false), true)
    expect(link(app.root, 'Link Google')).toBeUndefined()
    expect(app.root.textContent).toContain('Not set up on this server')
    app.stop()
  })

  it('says so, and offers no stale list, when the methods cannot be loaded', async () => {
    const app = await mountRoutedApp(
      '/account',
      {
        ...signedIn(passkeyOnly),
        'GET /api/auth/sign-in-methods': () => {
          throw new TypeError('Failed to fetch')
        },
      },
      true,
    )
    expect(app.root.querySelector('[role="status"]')?.textContent).toContain('Could not load your sign-in methods')
    expect(app.root.querySelector('[aria-labelledby="sign-in-methods"] ul')).toBeNull()
    app.stop()
  })

  it('is reachable from the account row in the sidebar', async () => {
    const app = await mountRoutedApp('/recipes', signedIn(passkeyOnly), true)
    expect(app.root.querySelector('nav a[href="/account"]')?.textContent).toContain('Cook')
    app.stop()
  })

  it('has the household, the people who eat here, the foods someone does not eat, Appearance, Model usage, Connections, Connect Claude, Your data and Sign out sections under the page heading, after the sign-in methods', async () => {
    const app = await mountRoutedApp('/account', signedIn(passkeyOnly), true)
    const headings = [...app.root.querySelectorAll('main h1, main h2')].map((h) => `${h.tagName} ${h.textContent}`)
    expect(headings).toEqual(['H1 Your account', 'H2 Ways to sign in', 'H2 Your household', 'H2 People who eat here', 'H2 Foods someone does not eat', 'H2 Appearance', 'H2 Model usage', 'H2 Connections', 'H2 Connect Claude', 'H2 Your data', 'H2 Sign out'])
    app.stop()
  })

  it('needs a signed-in session', async () => {
    const app = await mountRoutedApp('/account?problem=external-login-taken')
    expect(app.where().name).toBe('sign-in')
    app.stop()
  })
})
