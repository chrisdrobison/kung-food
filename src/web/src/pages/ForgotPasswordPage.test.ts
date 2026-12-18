import { describe, expect, it } from 'vitest'
import { problem } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'

const accepted = { 'POST /api/auth/password/reset/request': () => new Response(null, { status: 202 }) }
const linkTo = (root: HTMLElement, text: string) =>
  [...root.querySelectorAll('a')].find((a) => a.textContent?.includes(text))

describe('forgot password page', () => {
  it('asks for an email and links back to sign in', async () => {
    const app = await mountRoutedApp('/forgot-password', accepted)
    expect(app.where().name).toBe('forgot-password')
    expect(app.root.querySelector('h1')?.textContent).toBe('Forgot password')
    expect(app.input('Email').type).toBe('email')
    expect(app.input('Email').getAttribute('autocomplete')).toBe('email')
    expect(linkTo(app.root, 'Back to sign in')?.getAttribute('href')).toBe('/sign-in')
    app.stop()
  })

  it('sends the trimmed email and shows what to do next in place of the form', async () => {
    const app = await mountRoutedApp('/forgot-password', accepted)
    app.type(app.input('Email'), '  ana@example.com ')
    app.button('Send reset link').click()
    await app.settle()

    const request = app.requests.find((r) => r.url.endsWith('/password/reset/request'))!
    expect(await request.json()).toEqual({ email: 'ana@example.com' })
    const status = app.root.querySelector('[role="status"]')!
    expect(status.textContent).toContain('Check your email')
    expect(status.textContent).toContain('If an account uses that email, a link to set a new password is on its way.')
    expect(app.root.querySelector('form')).toBeNull()
    expect(linkTo(app.root, 'Back to sign in')).toBeDefined()
    app.stop()
  })

  it('says sending needs a connection and keeps the form to try again', async () => {
    const app = await mountRoutedApp('/forgot-password', {
      'POST /api/auth/password/reset/request': () => {
        throw new TypeError('Failed to fetch')
      },
    })
    app.type(app.input('Email'), 'ana@example.com')
    app.button('Send reset link').click()
    await app.settle()

    expect(app.root.textContent).toContain('Sending needs a connection.')
    expect(app.root.textContent).not.toContain('Check your email')
    expect(app.button('Send reset link')).toBeDefined()
    app.stop()
  })

  it('shows the problem detail, announces it and moves focus to it when the server sends no email', async () => {
    const app = await mountRoutedApp('/forgot-password', {
      'POST /api/auth/password/reset/request': () =>
        problem(404, 'email-not-configured', 'This server cannot send email.'),
    })
    app.type(app.input('Email'), 'ana@example.com')
    app.button('Send reset link').click()
    await app.settle()

    const alert = app.root.querySelector<HTMLElement>('[role="alert"]')!
    expect(alert.textContent).toContain('This server cannot send email.')
    expect(document.activeElement).toBe(alert)
    app.stop()
  })

  it('is reachable by a signed-in visitor', async () => {
    const { cook } = await import('@/test/authFakes')
    const app = await mountRoutedApp('/forgot-password', { 'GET /api/auth/me': () => Response.json(cook) })
    expect(app.where().name).toBe('forgot-password')
    app.stop()
  })
})
