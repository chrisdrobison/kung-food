import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { chooseFromMenu, findMenuButton } from '@/test/menus'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog } from '@/test/queries'

let browser: ReturnType<typeof stubPasskeyBrowser>
let mounted: { unmount: () => void } | null = null

const buildGoogleRoutes = (subject: string) => ({ provider: 'google', subject, linkedAt: '2026-12-07T10:00:00Z' })
const unlinkPath = (subject: string) => `DELETE /api/auth/external-logins/google/${subject}`

const open = async (methods: () => object, extra: Record<string, () => Response> = {}) => {
  const app = await mountRoutedApp(
    '/account',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/auth/providers': () => Response.json({ google: true }),
      'GET /api/auth/sign-in-methods': () => Response.json(methods()),
      ...extra,
    },
    true,
  )
  mounted = app
  return app
}

const rows = (root: HTMLElement) => root.querySelectorAll('[data-google-login]')
const remove = (root: HTMLElement, at = 0) => chooseFromMenu([...root.querySelectorAll<HTMLButtonElement>('button[aria-label="More for Google"]')][at]!, 'Remove')
const inDialog = (name: string) => findDialog()!.querySelector<HTMLButtonElement>(`[data-google-${name}]`)!

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  mounted?.unmount()
  mounted = null
  browser.restore()
  vi.unstubAllGlobals()
})

describe('removing a Google sign-in', () => {
  it('asks first, then removes the link and shows the Link Google button again', async () => {
    let logins = [buildGoogleRoutes('sub-1')]
    const app = await open(() => ({ passkeys: 1, externalLogins: logins }), {
      [unlinkPath('sub-1')]: () => {
        logins = []
        return new Response(null, { status: 204 })
      },
    })

    await remove(app.root)
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(findDialog()!.textContent).toContain('You will no longer be able to sign in with this Google account.')
    expect(app.requests.some((r) => r.method === 'DELETE')).toBe(false)
    inDialog('confirm').click()

    await vi.waitFor(() => expect(rows(app.root).length).toBe(0))
    expect([...app.root.querySelectorAll('a')].some((a) => a.textContent?.includes('Link Google'))).toBe(true)
    app.stop()
  })

  it('removes nothing when the confirmation is cancelled', async () => {
    const app = await open(() => ({ passkeys: 1, externalLogins: [buildGoogleRoutes('sub-1')] }))

    await remove(app.root)
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    inDialog('cancel').click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(app.requests.some((r) => r.method === 'DELETE')).toBe(false)
    expect(rows(app.root).length).toBe(1)
    app.stop()
  })

  it('has a Remove for each of two links and removes the one chosen', async () => {
    let logins = [buildGoogleRoutes('sub-1'), buildGoogleRoutes('sub-2')]
    const app = await open(() => ({ passkeys: 0, externalLogins: logins }), {
      [unlinkPath('sub-2')]: () => {
        logins = [logins[0]!]
        return new Response(null, { status: 204 })
      },
    })

    expect(app.root.querySelectorAll('button[aria-label="More for Google"]').length).toBe(2)
    await remove(app.root, 1)
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    inDialog('confirm').click()

    await vi.waitFor(() => expect(rows(app.root).length).toBe(1))
    expect(app.requests.filter((r) => r.method === 'DELETE').map((r) => new URL(r.url).pathname)).toEqual([
      '/api/auth/external-logins/google/sub-2',
    ])
    app.stop()
  })

  it('gives the only way to sign in no button, and says why in one sentence', async () => {
    const app = await open(() => ({ passkeys: 0, externalLogins: [buildGoogleRoutes('sub-1')] }))

    expect(findMenuButton(app.root, 'More for Google')).toBeNull()
    expect(app.root.querySelector('[data-google-only]')?.textContent).toBe('It is your only way to sign in.')
    app.stop()
  })

  it('gives the only Google login a Remove when a password is the way left', async () => {
    const app = await open(() => ({ passkeys: 0, externalLogins: [buildGoogleRoutes('sub-1')], password: true }))

    expect(findMenuButton(app.root, 'More for Google')).not.toBeNull()
    expect(app.root.querySelector('[data-google-only]')).toBeNull()
    app.stop()
  })

  it('says what the server said when it refuses, and shows the list as it now is', async () => {
    const app = await open(() => ({ passkeys: 1, externalLogins: [buildGoogleRoutes('sub-1')] }), {
      [unlinkPath('sub-1')]: () =>
        makeProblemResponse(409, 'It is the only way to sign in', 'This is the only way to sign in, so it cannot be removed.'),
    })

    await remove(app.root)
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    inDialog('confirm').click()

    await expectToast('cannot be removed')
    app.stop()
  })

  it('needs a connection: offline it offers no Remove and says so', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open(() => ({ passkeys: 1, externalLogins: [buildGoogleRoutes('sub-1')] }))

    expect(findMenuButton(app.root, 'More for Google')).toBeNull()
    expect(app.root.querySelector('[data-google-offline]')?.textContent).toBe('Removing needs a connection.')
    app.stop()
  })
})
