import { describe, expect, it, vi } from 'vitest'
import { makeProblemResponse } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { expectToast } from '@/test/toasts'

const accepted = { 'POST /api/auth/password/reset/request': () => new Response(null, { status: 202 }) }
const findLinkTo = (root: HTMLElement, text: string) =>
  [...root.querySelectorAll('a')].find((a) => a.textContent?.includes(text))

describe('forgot password page', () => {
  it('asks for an email and links back to sign in', async () => {
    const app = await mountRoutedApp('/forgot-password', accepted)
    expect(app.where().name).toBe('forgot-password')
    expect(app.root.querySelector('h1')?.textContent).toBe('Forgot password')
    expect(app.input('Email').type).toBe('email')
    expect(app.input('Email').getAttribute('autocomplete')).toBe('email')
    expect(findLinkTo(app.root, 'Back to sign in')?.getAttribute('href')).toBe('/sign-in')
    app.stop()
  })

  it('asks for an address before it sends anything', async () => {
    const app = await mountRoutedApp('/forgot-password', accepted)
    app.type(app.input('Email'), '  ')
    app.button('Send reset link').click()
    await app.settle()

    expect(app.input('Email').getAttribute('aria-invalid')).toBe('true')
    expect(app.root.textContent).toContain('Enter your email address.')
    expect(app.requests.some((r) => r.url.endsWith('/password/reset/request'))).toBe(false)
    app.stop()
  })

  it('sends the trimmed email and shows what to do next in place of the form', async () => {
    const app = await mountRoutedApp('/forgot-password', accepted)
    app.type(app.input('Email'), '  ana@example.com ')
    app.button('Send reset link').click()
    await app.settle()

    const request = app.requests.find((r) => r.url.endsWith('/password/reset/request'))!
    expect(await request.json()).toEqual({ email: 'ana@example.com' })
    const heading = app.root.querySelector('h1')!
    expect(heading.textContent).toBe('Check your email')
    await vi.waitFor(() => expect(document.activeElement).toBe(heading))
    expect(app.root.textContent).toContain('If ana@example.com has an account, a link is on its way.')
    expect(app.root.querySelector('form')).toBeNull()
    expect(findLinkTo(app.root, 'Back to sign in')).toBeDefined()
    app.stop()
  })

  it('shows the address as text, never as HTML', async () => {
    const app = await mountRoutedApp('/forgot-password', accepted)
    app.type(app.input('Email'), '<img src=x>@example.com')
    app.button('Send reset link').click()
    await app.settle()

    expect(app.root.textContent).toContain('If <img src=x>@example.com has an account')
    expect(app.root.querySelector('img[src="x"]')).toBeNull()
    app.stop()
  })

  it('brings the form back empty from "Send it to another address"', async () => {
    const app = await mountRoutedApp('/forgot-password', accepted)
    app.type(app.input('Email'), 'ana@example.com')
    app.button('Send reset link').click()
    await app.settle()

    app.button('Send it to another address').click()
    await app.settle()
    expect(app.input('Email').value).toBe('')
    expect(app.root.querySelector('h1')?.textContent).toBe('Forgot password')
    expect(document.activeElement).toBe(app.input('Email'))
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

  it('shows the problem detail in a toast when the server sends no email', async () => {
    const app = await mountRoutedApp('/forgot-password', {
      'POST /api/auth/password/reset/request': () =>
        makeProblemResponse(404, 'email-not-configured', 'This server cannot send email.'),
    })
    app.type(app.input('Email'), 'ana@example.com')
    app.button('Send reset link').click()
    await app.settle()

    await expectToast('This server cannot send email.')
    app.stop()
  })

  it('is reachable by a signed-in visitor', async () => {
    const { cook } = await import('@/test/authFakes')
    const app = await mountRoutedApp('/forgot-password', { 'GET /api/auth/me': () => Response.json(cook) })
    expect(app.where().name).toBe('forgot-password')
    app.stop()
  })
})
