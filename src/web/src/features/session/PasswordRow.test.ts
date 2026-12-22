import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { chooseFromMenu, readEntryNamed, findMenuButton, openMenu, closeMenu } from '@/test/menus'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog } from '@/test/queries'

let browser: ReturnType<typeof stubPasskeyBrowser>
let mounted: { unmount: () => void } | null = null

type Methods = { passkeys: number; externalLogins: object[]; password: boolean }

const google = { provider: 'google', subject: 'sub-1', linkedAt: '2026-12-07T10:00:00Z' }

const open = async (methods: () => Methods, extra: Record<string, () => Response> = {}) => {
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

const row = (root: HTMLElement) => root.querySelector<HTMLElement>('[data-password]')!
const findField = (label: string) => {
  const found = [...findDialog()!.querySelectorAll('label')].find((l) => l.textContent?.includes(label))
  return findDialog()!.querySelector<HTMLInputElement>(`#${found?.getAttribute('for')}`)!
}
const type = (input: HTMLInputElement, value: string) => {
  input.value = value
  input.dispatchEvent(new Event('input', { bubbles: true }))
}
const confirm = () => findDialog()!.querySelector<HTMLButtonElement>('[data-password-confirm]')!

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

describe('the password row on the account page', () => {
  it('says Not set and offers Set a password to an account with none', async () => {
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password: false }))

    expect(row(app.root).textContent).toContain('Not set')
    expect(app.root.querySelector('[data-password-set]')?.textContent).toContain('Set a password')
    expect(findMenuButton(app.root, 'More for Password')).toBeNull()
    app.stop()
  })

  it('sets a first password from a dialog that asks only for the new one, and shows it as set', async () => {
    let password = false
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password }), {
      'PUT /api/auth/password': () => {
        password = true
        return new Response(null, { status: 204 })
      },
    })

    app.root.querySelector<HTMLButtonElement>('[data-password-set]')!.click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(findDialog()!.textContent).toContain('Set a password')
    expect(findDialog()!.textContent).toContain('At least 12 characters.')
    expect(findDialog()!.textContent).not.toContain('Current password')
    expect(findField('New password').type).toBe('password')
    expect(findField('New password').getAttribute('autocomplete')).toBe('new-password')
    type(findField('New password'), 'correct horse battery')
    confirm().click()

    await vi.waitFor(() => expect(row(app.root).textContent).toContain('Set'))
    await vi.waitFor(() => expect(findDialog()).toBeNull())
    const put = app.requests.find((r) => r.method === 'PUT')!
    expect(await put.json()).toEqual({ currentPassword: null, newPassword: 'correct horse battery' })
    expect(row(app.root).textContent).not.toContain('Not set')
    app.stop()
  })

  it('offers Change, then Remove last as danger, on a password with another way in', async () => {
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password: true }))

    await openMenu(findMenuButton(app.root, 'More for Password')!)
    expect(readEntryNamed('Change')).toBeDefined()
    expect(readEntryNamed('Remove')).toBeDefined()
    const names = [...document.body.querySelectorAll('[role="menuitem"]')].map((e) => e.textContent?.trim())
    expect(names).toEqual(['Change', 'Remove'])
    await closeMenu()
    app.stop()
  })

  it('changes the password with the current one and the new one', async () => {
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password: true }), {
      'PUT /api/auth/password': () => new Response(null, { status: 204 }),
    })

    await chooseFromMenu(findMenuButton(app.root, 'More for Password')!, 'Change')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(findDialog()!.textContent).toContain('Change password')
    expect(findField('Current password').getAttribute('autocomplete')).toBe('current-password')
    type(findField('Current password'), 'correct horse battery')
    type(findField('New password'), 'another long password')
    confirm().click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    const put = app.requests.find((r) => r.method === 'PUT')!
    expect(await put.json()).toEqual({ currentPassword: 'correct horse battery', newPassword: 'another long password' })
    app.stop()
  })

  it('ties a wrong current password to its field in the words of the page and keeps the dialog open', async () => {
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password: true }), {
      'PUT /api/auth/password': () => makeProblemResponse(403, 'current-password-wrong', 'That is not the current password.'),
    })

    await chooseFromMenu(findMenuButton(app.root, 'More for Password')!, 'Change')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    type(findField('Current password'), 'not the one')
    type(findField('New password'), 'another long password')
    confirm().click()

    await vi.waitFor(() => expect(findDialog()!.textContent).toContain('That is not your current password.'))
    expect(findField('Current password').getAttribute('aria-invalid')).toBe('true')
    app.stop()
  })

  it('ties a refused length to the new password field', async () => {
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password: false }), {
      'PUT /api/auth/password': () => makeProblemResponse(400, 'password-invalid', 'A password has 12 to 128 characters.'),
    })

    app.root.querySelector<HTMLButtonElement>('[data-password-set]')!.click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    type(findField('New password'), 'short')
    confirm().click()

    await vi.waitFor(() => expect(findDialog()!.textContent).toContain('A password has 12 to 128 characters.'))
    expect(findField('New password').getAttribute('aria-invalid')).toBe('true')
    app.stop()
  })

  it('says what the server said when the password is locked', async () => {
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password: true }), {
      'PUT /api/auth/password': () =>
        makeProblemResponse(429, 'password-locked', 'Too many wrong passwords. Try again in 15 minutes, or sign in another way.'),
    })

    await chooseFromMenu(findMenuButton(app.root, 'More for Password')!, 'Change')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    type(findField('Current password'), 'correct horse battery')
    type(findField('New password'), 'another long password')
    confirm().click()

    await expectToast('Too many wrong passwords.')
    app.stop()
  })

  it('asks first, then removes the password', async () => {
    let password = true
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password }), {
      'DELETE /api/auth/password': () => {
        password = false
        return new Response(null, { status: 204 })
      },
    })

    await chooseFromMenu(findMenuButton(app.root, 'More for Password')!, 'Remove')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    expect(findDialog()!.textContent).toContain('Remove password?')
    expect(findDialog()!.textContent).toContain('You will no longer be able to sign in with a password.')
    expect(app.requests.some((r) => r.method === 'DELETE')).toBe(false)
    confirm().click()

    await vi.waitFor(() => expect(row(app.root).textContent).toContain('Not set'))
    app.stop()
  })

  it('removes nothing when the confirmation is cancelled', async () => {
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password: true }))

    await chooseFromMenu(findMenuButton(app.root, 'More for Password')!, 'Remove')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    findDialog()!.querySelector<HTMLButtonElement>('[data-password-cancel]')!.click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(app.requests.some((r) => r.method === 'DELETE')).toBe(false)
    app.stop()
  })

  it('gives a password that is the only way in Change alone and says why in one sentence', async () => {
    const app = await open(() => ({ passkeys: 0, externalLogins: [], password: true }))

    expect(row(app.root).querySelector('[data-password-only]')?.textContent).toBe('It is your only way to sign in.')
    await openMenu(findMenuButton(app.root, 'More for Password')!)
    expect([...document.body.querySelectorAll('[role="menuitem"]')].map((e) => e.textContent?.trim())).toEqual(['Change'])
    await closeMenu()
    app.stop()
  })

  it('does not count the password as the only way in when a Google login is beside it', async () => {
    const app = await open(() => ({ passkeys: 0, externalLogins: [google], password: true }))

    expect(row(app.root).querySelector('[data-password-only]')).toBeNull()
    expect(app.root.querySelector('[data-google-only]')).toBeNull()
    expect(findMenuButton(app.root, 'More for Google')).not.toBeNull()
    app.stop()
  })

  it('offers no actions offline and says why', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password: true }))

    expect(findMenuButton(app.root, 'More for Password')).toBeNull()
    expect(row(app.root).querySelector('[data-password-offline]')?.textContent).toBe('Changing needs a connection.')
    app.stop()
  })
})
