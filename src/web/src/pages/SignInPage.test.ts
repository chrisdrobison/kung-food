import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, problem, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'

let browser: ReturnType<typeof stubPasskeyBrowser>

const ceremony = {
  'POST /api/auth/sign-in/begin': () => Response.json({ challenge: 'BAUG' }),
  'POST /api/auth/sign-in/finish': () => Response.json(cook),
}

beforeEach(() => {
  localStorage.clear()
  browser = stubPasskeyBrowser()
})
afterEach(() => browser.restore())

describe('sign-in page', () => {
  it('signs the visitor in with a passkey and returns them to where they were going', async () => {
    const app = await mountRoutedApp('/pantry', ceremony)
    expect(app.where().name).toBe('sign-in')
    expect(app.root.querySelector('h1')?.textContent).toBe('Sign in')

    app.button('Sign in with a passkey').click()
    await app.settle()

    expect(browser.get).toHaveBeenCalledOnce()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/pantry'))
    app.stop()
  })

  it('goes to the start page when nobody was going anywhere', async () => {
    const app = await mountRoutedApp('/sign-in', ceremony)
    app.button('Sign in with a passkey').click()
    await app.settle()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
    app.stop()
  })

  it('shows the API detail when the passkey is rejected, announces it and moves focus to it', async () => {
    const app = await mountRoutedApp('/pantry', {
      ...ceremony,
      'POST /api/auth/sign-in/finish': () => problem(401, 'sign-in-failed', 'That passkey did not sign you in.'),
    })
    app.button('Sign in with a passkey').click()
    await app.settle()

    const alert = app.root.querySelector<HTMLElement>('[role="alert"]')!
    expect(alert.textContent).toContain('That passkey did not sign you in.')
    expect(document.activeElement).toBe(alert)
    expect(app.where().name).toBe('sign-in')
    app.stop()
  })

  it('says so, in words, when the prompt is cancelled, and lets the visitor try again', async () => {
    const app = await mountRoutedApp('/sign-in', ceremony)
    browser.get.mockRejectedValueOnce(new DOMException('dismissed', 'NotAllowedError'))
    app.button('Sign in with a passkey').click()
    await app.settle()
    expect(app.root.querySelector('[role="alert"]')?.textContent).toMatch(/closed or timed out/)
    expect(app.root.textContent).not.toContain('NotAllowedError')

    app.button('Sign in with a passkey').click()
    await app.settle()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
    app.stop()
  })

  it('says when the browser has no passkey support and offers no button that cannot work', async () => {
    browser.restore()
    const app = await mountRoutedApp('/sign-in', ceremony)
    expect(app.root.textContent).toContain('cannot use passkeys')
    expect(app.button('Sign in with a passkey').disabled).toBe(true)
    app.stop()
  })

  it('tells an offline visitor that sign-in needs a connection, without a spinner', async () => {
    const app = await mountRoutedApp('/pantry', { 'GET /api/auth/me': () => { throw new TypeError('Failed to fetch') } })
    expect(app.where().name).toBe('sign-in')
    expect(app.root.querySelector('[role="status"]')?.textContent).toContain('You are offline')
    expect(app.button('Sign in with a passkey').disabled).toBe(false)
    app.stop()
  })

  it('links to registration and keeps where the visitor was going', async () => {
    const app = await mountRoutedApp('/pantry', ceremony)
    const link = [...app.root.querySelectorAll('a')].find((a) => a.textContent?.includes('Create an account'))!
    expect(link.getAttribute('href')).toBe('/register?redirect=/pantry')
    app.stop()
  })
})
