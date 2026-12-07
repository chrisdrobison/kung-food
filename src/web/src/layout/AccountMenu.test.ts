import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, problem, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { stubViewport } from '@/test/viewport'

let browser: ReturnType<typeof stubPasskeyBrowser>

const offline = (): Response => {
  throw new TypeError('Failed to fetch')
}

const signedIn = {
  'GET /api/auth/me': () => Response.json(cook),
  'POST /api/auth/sign-out': () => new Response(null, { status: 204 }),
}

beforeEach(() => {
  localStorage.clear()
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  vi.unstubAllGlobals()
  browser.restore()
})

describe.each([
  ['desktop', 1280],
  ['phone', 390],
])('the signed-in shell on %s', (_name, width) => {
  it('shows who is signed in and a way to sign out', async () => {
    stubViewport(width)
    const app = await mountRoutedApp('/recipes', signedIn, true)
    expect(app.root.textContent).toContain('Signed in as Cook')
    expect(app.button('Sign out')).toBeDefined()
    app.stop()
  })

  it('signs out, lands on sign-in without the app navigation, and keeps protected routes shut', async () => {
    stubViewport(width)
    const app = await mountRoutedApp('/pantry', signedIn, true)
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
    const app = await mountRoutedApp('/pantry', { ...signedIn, 'POST /api/auth/sign-out': offline }, true)
    app.button('Sign out').click()
    await app.settle()
    expect(app.root.querySelector('[role="alert"]')?.textContent).toMatch(/reach Kung Food/)
    expect(app.where().name).toBe('pantry')
    app.stop()
  })
})

describe('the signed-out shell', () => {
  it('shows the sign-in screen alone, with no navigation or account menu', async () => {
    stubViewport(390)
    const app = await mountRoutedApp('/pantry', { 'GET /api/auth/me': () => problem(401, 'unauthorised', 'Sign in.') }, true)
    expect(app.where().name).toBe('sign-in')
    expect(app.root.querySelector('nav')).toBeNull()
    expect(app.root.textContent).not.toContain('Signed in as')
    app.stop()
  })
})
