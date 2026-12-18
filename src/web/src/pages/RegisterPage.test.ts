import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, problem, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'

let browser: ReturnType<typeof stubPasskeyBrowser>

const ceremony = {
  'POST /api/auth/register/begin': () => Response.json({ challenge: 'BAUG' }),
  'POST /api/auth/register/finish': () => Response.json(cook),
}

beforeEach(() => {
  localStorage.clear()
  browser = stubPasskeyBrowser()
})
afterEach(() => browser.restore())

async function fillIn(app: Awaited<ReturnType<typeof mountRoutedApp>>, email = 'cook@example.com', name = 'Cook') {
  app.type(app.input('Email'), email)
  app.type(app.input('Your name'), name)
  app.button('Create account with a passkey').click()
  await app.settle()
}

const describedBy = (input: HTMLElement) =>
  input
    .getAttribute('aria-describedby')!
    .split(' ')
    .map((id) => document.getElementById(id)?.textContent?.trim())

describe('register page', () => {
  it('creates the account with a passkey and sends the new person where they were going', async () => {
    const app = await mountRoutedApp('/register?redirect=/pantry', ceremony)
    await fillIn(app)

    const begin = app.requests.find((r) => r.url.endsWith('/register/begin'))!
    expect(await begin.json()).toEqual({ email: 'cook@example.com', displayName: 'Cook' })
    expect(browser.create).toHaveBeenCalledOnce()
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/pantry'))
    app.stop()
  })

  it('labels both fields and asks the browser to fill them', async () => {
    const app = await mountRoutedApp('/register', ceremony)
    expect(app.input('Email').getAttribute('autocomplete')).toBe('email')
    expect(app.input('Your name').getAttribute('autocomplete')).toBe('name')
    app.stop()
  })

  it('asks for what is missing, ties each message to its field, and focuses the first one', async () => {
    const app = await mountRoutedApp('/register', ceremony)
    app.button('Create account with a passkey').click()
    await app.settle()

    const email = app.input('Email')
    const name = app.input('Your name')
    expect(email.getAttribute('aria-invalid')).toBe('true')
    expect(describedBy(email)).toContain('Enter your email address.')
    expect(name.getAttribute('aria-invalid')).toBe('true')
    expect(describedBy(name)).toContain('Enter the name your household calls you.')
    expect(document.activeElement).toBe(email)
    expect(app.requests.filter((r) => r.url.includes('/register/'))).toHaveLength(0)
    app.stop()
  })

  it('focuses the name when only the name is missing', async () => {
    const app = await mountRoutedApp('/register', ceremony)
    app.type(app.input('Email'), 'cook@example.com')
    app.button('Create account with a passkey').click()
    await app.settle()
    expect(document.activeElement).toBe(app.input('Your name'))
    app.stop()
  })

  it('says an email is taken on the email field, with the API detail', async () => {
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      'POST /api/auth/register/begin': () => problem(409, 'email-taken', 'An account already uses that email.'),
    })
    await fillIn(app)

    const email = app.input('Email')
    expect(email.getAttribute('aria-invalid')).toBe('true')
    expect(describedBy(email)).toContain('An account already uses that email.')
    expect(document.activeElement).toBe(email)
    expect(browser.create).not.toHaveBeenCalled()
    expect(app.where().name).toBe('register')
    app.stop()
  })

  it('clears a stale message when the person tries again', async () => {
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      'POST /api/auth/register/begin': () => problem(409, 'email-taken', 'An account already uses that email.'),
    })
    await fillIn(app)
    app.type(app.input('Email'), '')
    app.button('Create account with a passkey').click()
    await app.settle()
    expect(app.root.textContent).not.toContain('An account already uses that email.')
    app.stop()
  })

  it('shows a rejected passkey as an announced message and focuses it', async () => {
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      'POST /api/auth/register/finish': () =>
        problem(400, 'passkey-rejected', 'That passkey could not be verified. Try again.'),
    })
    await fillIn(app)

    const alert = app.root.querySelector<HTMLElement>('[role="alert"]')!
    expect(alert.textContent).toContain('That passkey could not be verified. Try again.')
    expect(document.activeElement).toBe(alert)
    app.stop()
  })

  it('says so in words when the person cancels the passkey prompt, and keeps what they typed', async () => {
    browser.create.mockRejectedValueOnce(new DOMException('dismissed', 'NotAllowedError'))
    const app = await mountRoutedApp('/register', ceremony)
    await fillIn(app)

    expect(app.root.querySelector('[role="alert"]')?.textContent).toMatch(/closed or timed out/)
    expect(app.root.textContent).not.toContain('NotAllowedError')
    expect(app.input('Email').value).toBe('cook@example.com')
    app.stop()
  })

  it('says when the browser has no passkey support and offers no button that cannot work', async () => {
    browser.restore()
    const app = await mountRoutedApp('/register', ceremony)
    expect(app.root.textContent).toContain('cannot use passkeys')
    expect(app.button('Create account with a passkey').disabled).toBe(true)
    app.stop()
  })

  it('offers Continue with Google, carrying where the person was going, only when the server has it', async () => {
    const google = (available: boolean) => ({
      ...ceremony,
      'GET /api/auth/providers': () => Response.json({ google: available }),
    })
    const find = (root: HTMLElement) =>
      [...root.querySelectorAll('a')].find((a) => a.textContent?.includes('Continue with Google'))

    const offered = await mountRoutedApp('/register?redirect=/pantry', google(true))
    expect(find(offered.root)?.getAttribute('href')).toBe('/api/auth/google/sign-in?returnUrl=%2Fpantry')
    offered.stop()

    const withheld = await mountRoutedApp('/register', google(false))
    expect(find(withheld.root)).toBeUndefined()
    withheld.stop()
  })

  it('links to sign-in', async () => {
    const app = await mountRoutedApp('/register?redirect=/pantry', ceremony)
    const link = [...app.root.querySelectorAll('a')].find((a) => a.textContent?.includes('Sign in'))!
    expect(link.getAttribute('href')).toBe('/sign-in?redirect=/pantry')
    app.stop()
  })

  describe('with a password', () => {
    const password = (answer: () => Response) => ({ ...ceremony, 'POST /api/auth/register/password': answer })

    async function create(app: Awaited<ReturnType<typeof mountRoutedApp>>, typed = 'correct horse battery') {
      app.type(app.input('Email'), 'cook@example.com')
      app.type(app.input('Your name'), 'Cook')
      app.type(app.input('Password'), typed)
      app.button('Create account with a password').click()
      await app.settle()
    }

    it('creates the account with a password and sends the new person where they were going', async () => {
      const app = await mountRoutedApp('/register?redirect=/pantry', password(() => Response.json(cook)))
      await create(app)

      const request = app.requests.find((r) => r.url.endsWith('/register/password'))!
      expect(await request.json()).toEqual({ email: 'cook@example.com', displayName: 'Cook', password: 'correct horse battery' })
      expect(browser.create).not.toHaveBeenCalled()
      await vi.waitFor(() => expect(app.where().fullPath).toBe('/pantry'))
      app.stop()
    })

    it('hints the length, hides what is typed, and asks the password manager to save a new password', async () => {
      const app = await mountRoutedApp('/register', ceremony)
      const field = app.input('Password')
      expect(field.type).toBe('password')
      expect(field.getAttribute('autocomplete')).toBe('new-password')
      expect(app.root.textContent).toContain('At least 12 characters.')
      app.stop()
    })

    it('asks for the email and name before it sends anything', async () => {
      const app = await mountRoutedApp('/register', password(() => Response.json(cook)))
      app.type(app.input('Password'), 'correct horse battery')
      app.button('Create account with a password').click()
      await app.settle()

      expect(app.input('Email').getAttribute('aria-invalid')).toBe('true')
      expect(app.requests.some((r) => r.url.endsWith('/register/password'))).toBe(false)
      app.stop()
    })

    it('ties the length refusal to the password field and focuses it', async () => {
      const app = await mountRoutedApp(
        '/register',
        password(() => problem(400, 'password-invalid', 'A password has 12 to 128 characters.')),
      )
      await create(app, 'short')

      const field = app.input('Password')
      expect(field.getAttribute('aria-invalid')).toBe('true')
      expect(describedBy(field)).toContain('A password has 12 to 128 characters.')
      expect(document.activeElement).toBe(field)
      app.stop()
    })

    it('ties a taken email to the email field', async () => {
      const app = await mountRoutedApp(
        '/register',
        password(() => problem(409, 'email-taken', 'An account already uses that email.')),
      )
      await create(app)

      expect(app.input('Email').getAttribute('aria-invalid')).toBe('true')
      app.stop()
    })

    it('stays usable when the browser has no passkeys', async () => {
      browser.restore()
      const app = await mountRoutedApp('/register', password(() => Response.json(cook)))
      expect(app.button('Create account with a password').disabled).toBe(false)
      expect(app.root.textContent).not.toContain('Open Kung Food')
      await create(app)
      await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
      app.stop()
    })
  })
})
