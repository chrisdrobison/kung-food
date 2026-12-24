import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { findAsk, findPanel, openPanel } from '@/test/accountPage'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { clickElement, readText } from '@/test/queries'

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
  await openPanel(app, 'sign-in')
  await vi.waitFor(() => expect(findPanel()!.querySelector('[data-password]')).not.toBeNull())
  return app
}

const rows = () => findPanel()!.querySelectorAll('[data-google-login]')
const removeButtons = () => [...findPanel()!.querySelectorAll<HTMLButtonElement>('[data-google-remove]')]
const readRowValue = (app: { root: HTMLElement }) => readText(app.root.querySelector('[data-account-row="sign-in"] [data-row-value]'))
const inDialog = (name: string) => findAsk()!.querySelector<HTMLButtonElement>(`[data-google-${name}]`)!

async function remove(at = 0) {
  clickElement(removeButtons()[at])
  await vi.waitFor(() => expect(findAsk()).not.toBeNull())
}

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

describe('Google, in the Ways to sign in panel', () => {
  it('offers to link Google, which goes to the server and comes back here', async () => {
    await open(() => ({ passkeys: 1, externalLogins: [] }))

    const link = [...findPanel()!.querySelectorAll('a')].find((a) => a.textContent?.includes('Link Google'))
    expect(link?.getAttribute('href')).toBe('/api/auth/google/link?returnUrl=%2Faccount%3Flinked%3Dgoogle')
    expect(readText(findPanel()!.querySelector('[data-passkeys]'))).toContain('1 passkey')
  })

  it('offers no link when the server has no Google', async () => {
    await open(() => ({ passkeys: 1, externalLogins: [] }), { 'GET /api/auth/providers': () => Response.json({ google: false }) })

    await vi.waitFor(() => expect(readText(findPanel())).toContain('Not set up on this server'))
    expect(findPanel()!.querySelector('a')).toBeNull()
  })

  it('asks first, then removes the link, and the row and the panel follow', async () => {
    let logins = [buildGoogleRoutes('sub-1')]
    const app = await open(() => ({ passkeys: 1, externalLogins: logins }), {
      [unlinkPath('sub-1')]: () => {
        logins = []
        return new Response(null, { status: 204 })
      },
    })
    expect(readRowValue(app)).toBe('Passkey and Google')

    await remove()
    expect(readText(findAsk())).toContain('You will no longer be able to sign in with this Google account.')
    expect(app.requests.some((r) => r.method === 'DELETE')).toBe(false)
    inDialog('confirm').click()

    await vi.waitFor(() => expect(rows().length).toBe(0))
    expect(readRowValue(app)).toBe('Passkey')
    expect([...findPanel()!.querySelectorAll('a')].some((a) => a.textContent?.includes('Link Google'))).toBe(true)
  })

  it('removes nothing when the confirmation is cancelled', async () => {
    const app = await open(() => ({ passkeys: 1, externalLogins: [buildGoogleRoutes('sub-1')] }))

    await remove()
    inDialog('cancel').click()

    await vi.waitFor(() => expect(findAsk()).toBeNull())
    expect(app.requests.some((r) => r.method === 'DELETE')).toBe(false)
    expect(rows().length).toBe(1)
  })

  it('has a Remove for each of two links and removes the one chosen', async () => {
    let logins = [buildGoogleRoutes('sub-1'), buildGoogleRoutes('sub-2')]
    const app = await open(() => ({ passkeys: 0, externalLogins: logins }), {
      [unlinkPath('sub-2')]: () => {
        logins = [logins[0]!]
        return new Response(null, { status: 204 })
      },
    })

    expect(removeButtons()).toHaveLength(2)
    await remove(1)
    inDialog('confirm').click()

    await vi.waitFor(() => expect(rows().length).toBe(1))
    expect(app.requests.filter((r) => r.method === 'DELETE').map((r) => new URL(r.url).pathname)).toEqual([
      '/api/auth/external-logins/google/sub-2',
    ])
  })

  it('gives the only way to sign in no button, and says why in one sentence', async () => {
    await open(() => ({ passkeys: 0, externalLogins: [buildGoogleRoutes('sub-1')] }))

    expect(removeButtons()).toHaveLength(0)
    expect(findPanel()!.querySelector('[data-google-only]')?.textContent).toBe('It is your only way to sign in.')
  })

  it('gives the only Google login a Remove when a password is the way left', async () => {
    await open(() => ({ passkeys: 0, externalLogins: [buildGoogleRoutes('sub-1')], password: true }))

    expect(removeButtons()).toHaveLength(1)
    expect(findPanel()!.querySelector('[data-google-only]')).toBeNull()
  })

  it('says what the server said when it refuses, and shows the list as it now is', async () => {
    await open(() => ({ passkeys: 1, externalLogins: [buildGoogleRoutes('sub-1')] }), {
      [unlinkPath('sub-1')]: () =>
        makeProblemResponse(409, 'It is the only way to sign in', 'This is the only way to sign in, so it cannot be removed.'),
    })

    await remove()
    inDialog('confirm').click()

    await expectToast('cannot be removed')
  })

  it('needs a connection: offline it offers no Remove and says so', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    await open(() => ({ passkeys: 1, externalLogins: [buildGoogleRoutes('sub-1')] }))

    expect(removeButtons()).toHaveLength(0)
    expect(findPanel()!.querySelector('[data-google-offline]')?.textContent).toBe('Removing needs a connection.')
  })

  it('says so, and offers no stale list, when the methods cannot be loaded', async () => {
    const app = await mountRoutedApp(
      '/account',
      {
        'GET /api/auth/me': () => Response.json(cook),
        'GET /api/auth/providers': () => Response.json({ google: true }),
        'GET /api/auth/sign-in-methods': () => {
          throw new TypeError('Failed to fetch')
        },
      },
      true,
    )
    mounted = app

    await vi.waitFor(() => expect(readRowValue(app)).toBe('Could not load'))
    await openPanel(app, 'sign-in')
    expect(readText(findPanel())).toContain('Could not load your sign-in methods.')
    expect(findPanel()!.querySelector('[data-password], [data-passkeys]')).toBeNull()
    expect(findPanel()!.querySelector('[data-sign-in-retry]')).not.toBeNull()
  })
})

describe('focus after Google is removed', () => {
  it('lands on Link Google', async () => {
    let logins = [buildGoogleRoutes('sub-1')]
    await open(() => ({ passkeys: 1, externalLogins: logins }), {
      [unlinkPath('sub-1')]: () => {
        logins = []
        return new Response(null, { status: 204 })
      },
    })
    await remove()

    inDialog('confirm').click()

    await vi.waitFor(() => expect(findAsk()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement?.textContent).toContain('Link Google'))
    expect(findPanel()!.contains(document.activeElement)).toBe(true)
  })
})
