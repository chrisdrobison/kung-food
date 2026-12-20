import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, problem, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { pendingInvitation, pendingSignUpInvite } from '@/features/invitations/pendingInvitation'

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

  describe('with Google', () => {
    const google = (available: boolean) => ({ 'GET /api/auth/providers': () => Response.json({ google: available }) })
    const continueLink = (root: HTMLElement) =>
      [...root.querySelectorAll('a')].find((a) => a.textContent?.includes('Continue with Google'))

    it('offers Continue with Google when the server says it is set up, carrying where the visitor was going', async () => {
      const app = await mountRoutedApp('/pantry', { ...ceremony, ...google(true) })
      expect(continueLink(app.root)?.getAttribute('href')).toBe('/api/auth/google/sign-in?returnUrl=%2Fpantry')
      app.stop()
    })

    it('offers no button and no error when Google is not set up', async () => {
      const app = await mountRoutedApp('/sign-in', { ...ceremony, ...google(false) })
      expect(continueLink(app.root)).toBeUndefined()
      expect(app.root.querySelector('[role="alert"]')).toBeNull()
      app.stop()
    })

    it('leaves the passkey path as it is when the providers cannot be asked', async () => {
      const app = await mountRoutedApp('/sign-in', {
        ...ceremony,
        'GET /api/auth/providers': () => {
          throw new TypeError('Failed to fetch')
        },
      })
      expect(continueLink(app.root)).toBeUndefined()
      expect(app.root.querySelector('[role="alert"]')).toBeNull()
      app.button('Sign in with a passkey').click()
      await app.settle()
      await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
      app.stop()
    })

    it('does not carry a return path that leaves the app', async () => {
      const app = await mountRoutedApp('/sign-in?redirect=//evil.example', { ...ceremony, ...google(true) })
      expect(continueLink(app.root)?.getAttribute('href')).toBe('/api/auth/google/sign-in?returnUrl=%2F')
      app.stop()
    })

    it.each([
      ['external-sign-in-failed', /did not finish/],
      ['external-email-unverified', /verified/],
      ['external-email-in-use', /sign in the way you did before.*link Google from your account/i],
      ['external-login-taken', /already linked to another/],
      ['external-sign-in-not-configured', /does not offer Google/],
      ['account-disabled', /This account is disabled by the server's admin\./],
      ['sign-ups-closed', /This server is invite only\..*Ask someone on this server for an invitation\./],
      ['invitation-not-usable', /This invitation can't be used\./],
      [
        'invitation-for-another-email',
        /This invitation is for another email address\..*Use the email address the invitation was sent to\./,
      ],
    ])('says what went wrong when Google was refused: %s', async (slug, message) => {
      const app = await mountRoutedApp(`/sign-in?problem=${slug}`, { ...ceremony, ...google(true) })
      const alert = app.root.querySelector<HTMLElement>('[role="alert"]')!
      expect(alert.textContent).toMatch(message)
      expect(document.activeElement).toBe(alert)
      app.stop()
    })

    it('forgets a waiting invitation that Google was told and the server refused', async () => {
      pendingInvitation.keep('dG9rZW50b2tlbnRva2VudG9rZW50b2tlbnRva2VudG9rZW4')
      const app = await mountRoutedApp('/sign-in?problem=invitation-not-usable', { ...ceremony, ...google(true) })
      expect(pendingInvitation.read()).toBeNull()
      app.stop()
    })

    it('forgets a waiting sign-up invite the server refused, and keeps one that is for another email', async () => {
      pendingSignUpInvite.keep('c2lnbnVwaW52aXRldG9rZW5zaWdudXBpbnZpdGV0b2s')
      const refused = await mountRoutedApp('/sign-in?problem=invitation-not-usable', { ...ceremony, ...google(true) })
      expect(pendingSignUpInvite.read()).toBeNull()
      refused.stop()

      pendingSignUpInvite.keep('c2lnbnVwaW52aXRldG9rZW5zaWdudXBpbnZpdGV0b2s')
      const another = await mountRoutedApp('/sign-in?problem=invitation-for-another-email', { ...ceremony, ...google(true) })
      expect(pendingSignUpInvite.read()).toBe('c2lnbnVwaW52aXRldG9rZW5zaWdudXBpbnZpdGV0b2s')
      another.stop()
    })

    it('shows nothing for a problem it does not know, and never echoes the query', async () => {
      const app = await mountRoutedApp('/sign-in?problem=%3Cb%3Eoops%3C%2Fb%3E', { ...ceremony, ...google(true) })
      expect(app.root.querySelector('[role="alert"]')).toBeNull()
      expect(app.root.innerHTML).not.toContain('oops')
      app.stop()
    })

    it('keeps the passkey button working after a refusal', async () => {
      const app = await mountRoutedApp('/sign-in?problem=external-email-in-use', { ...ceremony, ...google(true) })
      app.button('Sign in with a passkey').click()
      await app.settle()
      await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
      app.stop()
    })
  })

  describe('with a password', () => {
    const passwordSignIn = (answer: () => Response) => ({ ...ceremony, 'POST /api/auth/sign-in/password': answer })

    async function signInWith(app: Awaited<ReturnType<typeof mountRoutedApp>>, email = 'cook@example.com', password = 'correct horse battery') {
      app.type(app.input('Email'), email)
      app.type(app.input('Password'), password)
      app.button('Sign in with a password').click()
      await app.settle()
    }

    it('signs in with the email and password and returns the visitor to where they were going', async () => {
      const app = await mountRoutedApp('/pantry', passwordSignIn(() => Response.json(cook)))
      await signInWith(app)

      const request = app.requests.find((r) => r.url.endsWith('/sign-in/password'))!
      expect(await request.json()).toEqual({ email: 'cook@example.com', password: 'correct horse battery' })
      await vi.waitFor(() => expect(app.where().fullPath).toBe('/pantry'))
      app.stop()
    })

    it('asks the browser to fill the email and password, and hides what is typed', async () => {
      const app = await mountRoutedApp('/sign-in', ceremony)
      expect(app.input('Email').getAttribute('autocomplete')).toBe('email')
      expect(app.input('Password').getAttribute('autocomplete')).toBe('current-password')
      expect(app.input('Password').type).toBe('password')
      app.stop()
    })

    it('puts the passkey button first and the password form after it', async () => {
      const app = await mountRoutedApp('/sign-in', ceremony)
      const passkey = app.button('Sign in with a passkey')
      const password = app.button('Sign in with a password')
      expect(passkey.compareDocumentPosition(password) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
      app.stop()
    })

    it('shows the one answer for a failed sign-in, announces it and moves focus to it', async () => {
      const app = await mountRoutedApp(
        '/sign-in',
        passwordSignIn(() => problem(401, 'sign-in-failed', 'That email and password did not sign you in.')),
      )
      await signInWith(app)

      const alert = app.root.querySelector<HTMLElement>('[role="alert"]')!
      expect(alert.textContent).toContain('Could not sign you in')
      expect(alert.textContent).toContain('That email and password did not sign you in.')
      expect(document.activeElement).toBe(alert)
      expect(app.where().name).toBe('sign-in')
      app.stop()
    })

    it('says the account is disabled when the server refuses it so', async () => {
      const app = await mountRoutedApp(
        '/sign-in',
        passwordSignIn(() => problem(403, 'account-disabled', "This account is disabled by the server's admin.")),
      )
      await signInWith(app)

      expect(app.root.querySelector('[role="alert"]')?.textContent).toContain("This account is disabled by the server's admin.")
      app.stop()
    })

    it('says what the server said when password sign-in is locked', async () => {
      const app = await mountRoutedApp(
        '/sign-in',
        passwordSignIn(() => problem(429, 'password-locked', 'Too many wrong passwords. Try again in 15 minutes, or sign in another way.')),
      )
      await signInWith(app)

      expect(app.root.querySelector('[role="alert"]')?.textContent).toContain('Too many wrong passwords. Try again in 15 minutes, or sign in another way.')
      app.stop()
    })

    it('stays usable when the browser has no passkeys, and its notice does not say a passkey is needed', async () => {
      browser.restore()
      const app = await mountRoutedApp('/sign-in', passwordSignIn(() => Response.json(cook)))
      expect(app.root.textContent).toContain('This browser cannot use passkeys.')
      expect(app.root.textContent).not.toContain('Open Kung Food')
      expect(app.button('Sign in with a password').disabled).toBe(false)
      await signInWith(app)
      await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
      app.stop()
    })
  })

  describe('forgot password', () => {
    const offers = (passwordReset: boolean) => ({
      'GET /api/auth/providers': () => Response.json({ google: false, passwordReset }),
    })
    const forgot = (root: HTMLElement) => [...root.querySelectorAll('a')].find((a) => a.textContent?.includes('Forgot password?'))

    it('links to the forgot password page when the server can send email', async () => {
      const app = await mountRoutedApp('/sign-in', { ...ceremony, ...offers(true) })
      expect(forgot(app.root)?.getAttribute('href')).toBe('/forgot-password')
      const submit = app.button('Sign in with a password')
      expect(submit.compareDocumentPosition(forgot(app.root)!) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
      app.stop()
    })

    it('offers no link when the server cannot send email', async () => {
      const app = await mountRoutedApp('/sign-in', { ...ceremony, ...offers(false) })
      expect(forgot(app.root)).toBeUndefined()
      app.stop()
    })

    it('offers no link when the providers cannot be asked', async () => {
      const app = await mountRoutedApp('/sign-in', ceremony)
      expect(forgot(app.root)).toBeUndefined()
      app.stop()
    })

    it('says the password was changed after a reset', async () => {
      const app = await mountRoutedApp('/sign-in?notice=password-changed', ceremony)
      const status = app.root.querySelector('[role="status"]')!
      expect(status.textContent).toContain('Password changed')
      expect(status.textContent).toContain('Sign in with your new password.')
      app.stop()
    })

    it('shows nothing for a notice it does not know, and never echoes the query', async () => {
      const app = await mountRoutedApp('/sign-in?notice=%3Cb%3Eoops%3C%2Fb%3E', ceremony)
      expect(app.root.querySelector('[role="status"]')).toBeNull()
      expect(app.root.innerHTML).not.toContain('oops')
      app.stop()
    })
  })

  it('links to registration and keeps where the visitor was going', async () => {
    const app = await mountRoutedApp('/pantry', ceremony)
    const link = [...app.root.querySelectorAll('a')].find((a) => a.textContent?.includes('Create an account'))!
    expect(link.getAttribute('href')).toBe('/register?redirect=/pantry')
    app.stop()
  })
})
