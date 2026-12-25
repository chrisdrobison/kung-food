import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { closePanel, findAsk, findPanel, findPanelFrame, openPanel } from '@/test/accountPage'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { clickElement, readText } from '@/test/queries'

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
  await openPanel(app, 'sign-in')
  await vi.waitFor(() => expect(findPanel()!.querySelector('[data-password]')).not.toBeNull())
  return app
}

const row = () => findPanel()!.querySelector<HTMLElement>('[data-password]')
const form = () => findPanel()!.querySelector<HTMLFormElement>('[data-password-form]')
const findField = (label: string) => {
  const found = [...findPanel()!.querySelectorAll('label')].find((l) => l.textContent?.includes(label))
  return findPanel()!.querySelector<HTMLInputElement>(`#${found?.getAttribute('for')}`)!
}
const type = (input: HTMLInputElement, value: string) => {
  input.value = value
  input.dispatchEvent(new Event('input', { bubbles: true }))
}
const inFrame = (hook: string) => findPanelFrame()!.querySelector<HTMLButtonElement>(`[data-password-${hook}]`)
const confirm = () => inFrame('confirm')!
const inAsk = (hook: string) => findAsk()!.querySelector<HTMLButtonElement>(`[data-password-${hook}]`)!

async function startForm(hook: 'set' | 'change') {
  clickElement(row()!.querySelector(`[data-password-${hook}]`))
  await vi.waitFor(() => expect(form()).not.toBeNull())
}

async function askToRemove() {
  clickElement(row()!.querySelector('[data-password-remove]'))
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

describe('the password, in the Ways to sign in panel', () => {
  it('says Not set and offers Set a password to an account with none', async () => {
    await open(() => ({ passkeys: 1, externalLogins: [], password: false }))

    expect(row()!.textContent).toContain('Not set')
    expect(row()!.querySelector('[data-password-set]')?.textContent).toContain('Set a password')
    expect(row()!.querySelector('[data-password-change], [data-password-remove]')).toBeNull()
  })

  it('sets a first password from a form in the panel that asks only for the new one, with the form’s buttons at the foot', async () => {
    let password = false
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password }), {
      'PUT /api/auth/password': () => {
        password = true
        return new Response(null, { status: 204 })
      },
    })

    await startForm('set')
    expect(findAsk()).toBeNull()
    expect(readText(findPanel())).toContain('Set a password')
    expect(readText(findPanel())).toContain('At least 12 characters.')
    expect(readText(findPanel())).not.toContain('Current password')
    expect(findPanelFrame()!.querySelector('[data-panel-done]')).toBeNull()
    expect(findPanelFrame()!.querySelectorAll('button[class~="bg-primary"]')).toHaveLength(1)
    expect(findField('New password').type).toBe('password')
    expect(findField('New password').getAttribute('autocomplete')).toBe('new-password')
    type(findField('New password'), 'correct horse battery')
    confirm().click()

    await vi.waitFor(() => expect(form()).toBeNull())
    const put = app.requests.find((r) => r.method === 'PUT')!
    expect(await put.json()).toEqual({ currentPassword: null, newPassword: 'correct horse battery' })
    await vi.waitFor(() => expect(row()!.textContent).not.toContain('Not set'))
    expect(findPanelFrame()!.querySelector('[data-panel-done]')).not.toBeNull()
  })

  it('changes the password with the current one and the new one', async () => {
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password: true }), {
      'PUT /api/auth/password': () => new Response(null, { status: 204 }),
    })

    await startForm('change')
    expect(readText(findPanel())).toContain('Change password')
    expect(findField('Current password').getAttribute('autocomplete')).toBe('current-password')
    type(findField('Current password'), 'correct horse battery')
    type(findField('New password'), 'another long password')
    confirm().click()

    await vi.waitFor(() => expect(form()).toBeNull())
    const put = app.requests.find((r) => r.method === 'PUT')!
    expect(await put.json()).toEqual({ currentPassword: 'correct horse battery', newPassword: 'another long password' })
  })

  it('ties a wrong current password to its field, keeps the form, and Cancel goes back with nothing sent after it', async () => {
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password: true }), {
      'PUT /api/auth/password': () => makeProblemResponse(403, 'current-password-wrong', 'That is not the current password.'),
    })

    await startForm('change')
    type(findField('Current password'), 'not the one')
    type(findField('New password'), 'another long password')
    confirm().click()

    await vi.waitFor(() => expect(readText(findPanel())).toContain('That is not your current password.'))
    expect(findField('Current password').getAttribute('aria-invalid')).toBe('true')
    clickElement(inFrame('cancel'))
    await vi.waitFor(() => expect(form()).toBeNull())
    expect(app.requests.filter((r) => r.method === 'PUT')).toHaveLength(1)
    await vi.waitFor(() => expect(document.activeElement).toBe(row()!.querySelector('[data-password-change]')))
  })

  it('ties a refused length to the new password field', async () => {
    await open(() => ({ passkeys: 1, externalLogins: [], password: false }), {
      'PUT /api/auth/password': () => makeProblemResponse(400, 'password-invalid', 'A password has 12 to 128 characters.'),
    })

    await startForm('set')
    type(findField('New password'), 'short')
    confirm().click()

    await vi.waitFor(() => expect(readText(findPanel())).toContain('A password has 12 to 128 characters.'))
    expect(findField('New password').getAttribute('aria-invalid')).toBe('true')
  })

  it('says what the server said when the password is locked', async () => {
    await open(() => ({ passkeys: 1, externalLogins: [], password: true }), {
      'PUT /api/auth/password': () =>
        makeProblemResponse(429, 'password-locked', 'Too many wrong passwords. Try again in 15 minutes, or sign in another way.'),
    })

    await startForm('change')
    type(findField('Current password'), 'correct horse battery')
    type(findField('New password'), 'another long password')
    confirm().click()

    await expectToast('Too many wrong passwords.')
  })

  it('asks first, then removes the password', async () => {
    let password = true
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password }), {
      'DELETE /api/auth/password': () => {
        password = false
        return new Response(null, { status: 204 })
      },
    })

    await askToRemove()
    expect(readText(findAsk())).toContain('Remove password?')
    expect(readText(findAsk())).toContain('You will no longer be able to sign in with a password.')
    expect(app.requests.some((r) => r.method === 'DELETE')).toBe(false)
    inAsk('confirm').click()

    await vi.waitFor(() => expect(row()!.textContent).toContain('Not set'))
  })

  it('removes nothing when the confirmation is cancelled', async () => {
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password: true }))

    await askToRemove()
    inAsk('cancel').click()

    await vi.waitFor(() => expect(findAsk()).toBeNull())
    expect(findPanel()).not.toBeNull()
    expect(app.requests.some((r) => r.method === 'DELETE')).toBe(false)
  })

  it('gives a password that is the only way in Change alone and says why in one sentence', async () => {
    await open(() => ({ passkeys: 0, externalLogins: [], password: true }))

    expect(row()!.querySelector('[data-password-only]')?.textContent).toBe('It is your only way to sign in.')
    expect(row()!.querySelector('[data-password-change]')).not.toBeNull()
    expect(row()!.querySelector('[data-password-remove]')).toBeNull()
  })

  it('does not count the password as the only way in when a Google login is beside it', async () => {
    await open(() => ({ passkeys: 0, externalLogins: [google], password: true }))

    expect(row()!.querySelector('[data-password-only]')).toBeNull()
    expect(findPanel()!.querySelector('[data-google-only]')).toBeNull()
    expect(findPanel()!.querySelector('[data-google-remove]')).not.toBeNull()
  })

  it('offers no changes offline and says why', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    await open(() => ({ passkeys: 1, externalLogins: [], password: true }))

    expect(row()!.querySelector('button')).toBeNull()
    expect(row()!.querySelector('[data-password-offline]')?.textContent).toBe('Changing needs a connection.')
  })

  it('keeps nothing typed when the panel is closed and opened again', async () => {
    const app = await open(() => ({ passkeys: 1, externalLogins: [], password: false }))

    await startForm('set')
    type(findField('New password'), 'correct horse battery')
    findPanelFrame()!.querySelector<HTMLButtonElement>('[data-password-cancel]')!.click()
    await vi.waitFor(() => expect(form()).toBeNull())
    await closePanel()
    await openPanel(app, 'sign-in')

    expect(form()).toBeNull()
  })
})

describe('the password form’s focus and a late refusal', () => {
  const settle = () => new Promise((done) => setTimeout(done, 20))

  it.each([
    ['set', false, 'New password'],
    ['change', true, 'Current password'],
  ] as const)('focuses the first field of the %s form, and Cancel puts focus back on its button', async (mode, password, label) => {
    await open(() => ({ passkeys: 1, externalLogins: [], password }))

    await startForm(mode)
    await settle()
    expect(document.activeElement).toBe(findField(label))
    inFrame('cancel')!.focus()
    inFrame('cancel')!.click()

    await vi.waitFor(() => expect(document.activeElement).toBe(row()!.querySelector(`[data-password-${mode}]`)))
  })

  it('says as a toast that the password was refused when the form was closed before the answer', async () => {
    let refuse = () => {}
    await open(() => ({ passkeys: 1, externalLogins: [], password: false }), {
      'PUT /api/auth/password': () =>
        new Promise<Response>((answer) => (refuse = () => answer(makeProblemResponse(400, 'password-invalid', 'That password is too short.')))) as unknown as Response,
    })
    await startForm('set')
    type(findField('New password'), 'short')
    confirm().click()
    await settle()

    findField('New password').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))
    await vi.waitFor(() => expect(form()).toBeNull())
    refuse()

    await expectToast('That password is too short.')
  })

  it('keeps focus in the panel after the password is removed', async () => {
    let password = true
    await open(() => ({ passkeys: 1, externalLogins: [], password }), {
      'DELETE /api/auth/password': () => {
        password = false
        return new Response(null, { status: 204 })
      },
    })
    clickElement(row()!.querySelector('[data-password-remove]'))
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())

    inAsk('confirm').click()

    await vi.waitFor(() => expect(findAsk()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(row()!.querySelector('[data-password-set]')))
  })
})
