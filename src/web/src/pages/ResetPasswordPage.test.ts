import { afterEach, describe, expect, it, vi } from 'vitest'
import { makeProblemResponse } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { expectToast } from '@/test/toasts'

const token = 'Tq3v9Xk2mP7aLr4Zc8Nw1Yb6Hd5Js0GfUeRoIiSt_-'
const saved = { 'POST /api/auth/password/reset': () => new Response(null, { status: 204 }) }
const newPassword = 'a long enough password'
const findLinkTo = (root: HTMLElement, text: string) =>
  [...root.querySelectorAll('a')].find((a) => a.textContent?.includes(text))

function arriveWith(hash: string) {
  window.history.replaceState(null, '', `/reset-password${hash}`)
}

afterEach(() => window.history.replaceState(null, '', '/'))

async function save(app: Awaited<ReturnType<typeof mountRoutedApp>>, password = newPassword) {
  app.type(app.input('New password'), password)
  app.button('Save password').click()
  await app.settle()
}

describe('reset password page', () => {
  it('asks for a new password and hides what is typed', async () => {
    arriveWith(`#${token}`)
    const app = await mountRoutedApp('/reset-password', saved)
    expect(app.root.querySelector('h1')?.textContent).toBe('Set a new password')
    expect(app.input('New password').type).toBe('password')
    expect(app.input('New password').getAttribute('autocomplete')).toBe('new-password')
    expect(app.root.textContent).toContain('At least 12 characters.')
    app.stop()
  })

  it('takes the token out of the address bar as soon as it has read it', async () => {
    arriveWith(`#${token}`)
    const replace = vi.spyOn(window.history, 'replaceState')
    const app = await mountRoutedApp('/reset-password', saved)

    expect(replace).toHaveBeenCalledWith(window.history.state, '', '/reset-password')
    expect(window.location.hash).toBe('')
    expect(window.location.href).not.toContain(token)
    expect(app.where().fullPath).not.toContain(token)
    replace.mockRestore()
    app.stop()
  })

  it('sends the token and the new password, then goes to sign in with a notice and does not sign anyone in', async () => {
    arriveWith(`#${token}`)
    const app = await mountRoutedApp('/reset-password', saved)
    await save(app)

    const request = app.requests.find((r) => r.url.endsWith('/password/reset'))!
    expect(await request.json()).toEqual({ token, newPassword })
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/sign-in?notice=password-changed'))
    expect(app.root.textContent).toContain('Password changed')
    expect(window.location.href).not.toContain(token)
    app.stop()
  })

  it('keeps the form and the token when the password is refused, so the same link can try again', async () => {
    arriveWith(`#${token}`)
    let answer = makeProblemResponse(400, 'password-invalid', 'Use at least 12 characters.')
    const app = await mountRoutedApp('/reset-password', { 'POST /api/auth/password/reset': () => answer })
    await save(app, 'short')

    const field = app.input('New password')
    expect(field.getAttribute('aria-invalid')).toBe('true')
    expect(app.root.textContent).toContain('Use at least 12 characters.')
    expect(document.activeElement).toBe(field)

    answer = new Response(null, { status: 204 })
    await save(app)
    const bodies = await Promise.all(app.requests.filter((r) => r.url.endsWith('/password/reset')).map((r) => r.json()))
    expect(bodies.map((b) => b.token)).toEqual([token, token])
    app.stop()
  })

  it('says the link no longer works, with a way to ask for a new one, when the server refuses the token', async () => {
    arriveWith(`#${token}`)
    const app = await mountRoutedApp('/reset-password', {
      'POST /api/auth/password/reset': () => makeProblemResponse(404, 'password-reset-not-usable', 'Gone.'),
    })
    await save(app)

    const alert = app.root.querySelector<HTMLElement>('[role="alert"]')!
    expect(alert.textContent).toContain('This link no longer works')
    expect(alert.textContent).toContain('Ask for a new one.')
    expect(app.root.querySelector('form')).toBeNull()
    expect(findLinkTo(app.root, 'Forgot password')?.getAttribute('href')).toBe('/forgot-password')
    app.stop()
  })

  it.each(['', '#'])('says the link no longer works and sends nothing when there is no token (%j)', async (hash) => {
    arriveWith(hash)
    const app = await mountRoutedApp('/reset-password', saved)

    expect(app.root.textContent).toContain('This link no longer works')
    expect(findLinkTo(app.root, 'Forgot password')?.getAttribute('href')).toBe('/forgot-password')
    expect(app.root.querySelector('form')).toBeNull()
    expect(app.requests.some((r) => r.url.endsWith('/password/reset'))).toBe(false)
    app.stop()
  })

  it('says it could not reach the server on a network failure and keeps the form', async () => {
    arriveWith(`#${token}`)
    const app = await mountRoutedApp('/reset-password', {
      'POST /api/auth/password/reset': () => {
        throw new TypeError('Failed to fetch')
      },
    })
    await save(app)
    await expectToast('Could not reach Kung Food.')
    expect(app.button('Save password')).toBeDefined()
    app.stop()
  })
})
