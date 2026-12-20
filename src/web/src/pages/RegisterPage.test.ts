import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, problem, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { pendingInvitation } from '@/features/invitations/pendingInvitation'

let browser: ReturnType<typeof stubPasskeyBrowser>

const ceremony = {
  'POST /api/auth/register/begin': () => Response.json({ challenge: 'BAUG' }),
  'POST /api/auth/register/finish': () => Response.json(cook),
}

beforeEach(() => {
  localStorage.clear()
  sessionStorage.clear()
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

describe('register page on a server that may be invite only', () => {
  const token = 'dG9rZW50b2tlbnRva2VudG9rZW50b2tlbnRva2VudG9rZW4'
  const maple = { id: '11111111-0000-4000-8000-000000000002', name: 'Maple Street', role: 'Member' }
  const status = (inviteOnly: boolean) => ({ 'GET /api/auth/sign-ups': () => Response.json({ inviteOnly }) })
  const joined = { 'GET /api/households': () => Response.json([maple]) }
  const closedNotice = 'This server is invite only.'
  const link = (root: HTMLElement, label: string) => [...root.querySelectorAll('a')].find((a) => a.textContent?.includes(label))

  it('shows no form, and a way to sign in, when the server is invite only and nobody holds an invitation', async () => {
    const app = await mountRoutedApp('/register?redirect=/pantry', { ...ceremony, ...status(true) })

    expect(app.root.querySelector('h1')?.textContent).toBe(closedNotice)
    expect(app.root.textContent).toContain('Ask someone on this server for an invitation.')
    expect(app.root.querySelector('form')).toBeNull()
    expect(link(app.root, 'Sign in')?.getAttribute('href')).toBe('/sign-in?redirect=/pantry')
    app.stop()
  })

  it('shows the form as before when the server is open', async () => {
    const app = await mountRoutedApp('/register', { ...ceremony, ...status(false) })

    expect(app.root.querySelector('h1')?.textContent).toBe('Create your account')
    expect(app.root.querySelector('form')).not.toBeNull()
    app.stop()
  })

  it('shows the form when the server cannot be asked, since the server refuses what it must', async () => {
    const app = await mountRoutedApp('/register', ceremony)

    expect(app.root.querySelector('form')).not.toBeNull()
    app.stop()
  })

  it('shows the form on an invite-only server when an invitation is waiting, and does not ask', async () => {
    pendingInvitation.keep(token)
    const app = await mountRoutedApp('/register', { ...ceremony, ...status(true) })

    expect(app.root.querySelector('form')).not.toBeNull()
    expect(app.requests.some((r) => r.url.endsWith('/api/auth/sign-ups'))).toBe(false)
    app.stop()
  })

  it('sends the invitation with a passkey, forgets it, chooses the joined household and goes to the recipes', async () => {
    pendingInvitation.keep(token)
    const app = await mountRoutedApp('/register?redirect=/households/join', { ...ceremony, ...joined })
    await fillIn(app)

    const begin = app.requests.find((r) => r.url.endsWith('/register/begin'))!
    const finish = app.requests.find((r) => r.url.endsWith('/register/finish'))!
    expect(await begin.json()).toEqual({ email: 'cook@example.com', displayName: 'Cook', invitation: token })
    expect(finish.headers.get('X-KF-Invitation')).toBe(token)
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
    expect(pendingInvitation.read()).toBeNull()
    app.stop()
  })

  it('sends the invitation with a password and forgets it', async () => {
    pendingInvitation.keep(token)
    const app = await mountRoutedApp('/register', { ...ceremony, ...joined, 'POST /api/auth/register/password': () => Response.json(cook) })
    app.type(app.input('Email'), 'cook@example.com')
    app.type(app.input('Your name'), 'Cook')
    app.type(app.input('Password'), 'correct horse battery')
    app.button('Create account with a password').click()
    await app.settle()

    const request = app.requests.find((r) => r.url.endsWith('/register/password'))!
    expect(await request.json()).toEqual({
      email: 'cook@example.com',
      displayName: 'Cook',
      password: 'correct horse battery',
      invitation: token,
    })
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
    expect(pendingInvitation.read()).toBeNull()
    app.stop()
  })

  it('forgets an invitation the server cannot use and says so above the form', async () => {
    pendingInvitation.keep(token)
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      ...status(false),
      'POST /api/auth/register/begin': () => problem(404, 'invitation-not-usable', 'That invitation cannot be used.'),
    })
    await fillIn(app)

    expect(pendingInvitation.read()).toBeNull()
    const alert = app.root.querySelector('[role="alert"]')!
    expect(alert.textContent).toContain("This invitation can't be used.")
    expect(app.root.querySelector('form')).not.toBeNull()
    expect(browser.create).not.toHaveBeenCalled()
    app.stop()
  })

  it('shows the invite-only screen under that message when the invitation cannot be used and the server is closed', async () => {
    pendingInvitation.keep(token)
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      ...status(true),
      'POST /api/auth/register/begin': () => problem(404, 'invitation-not-usable', 'That invitation cannot be used.'),
    })
    await fillIn(app)

    expect(app.root.querySelector('[role="alert"]')?.textContent).toContain("This invitation can't be used.")
    expect(app.root.querySelector('h1')?.textContent).toBe(closedNotice)
    expect(app.root.querySelector('form')).toBeNull()
    app.stop()
  })

  it('shows the invite-only screen when the server closes while the form is open', async () => {
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      ...status(false),
      'POST /api/auth/register/begin': () => problem(403, 'sign-ups-closed', 'Ask someone on this server for an invitation.'),
    })
    await fillIn(app)

    expect(app.root.querySelector('h1')?.textContent).toBe(closedNotice)
    expect(app.root.querySelector('form')).toBeNull()
    app.stop()
  })

  it('submits the Continue with Google form, with the invitation, only while one is waiting', async () => {
    const google = { 'GET /api/auth/providers': () => Response.json({ google: true }) }
    const without = await mountRoutedApp('/register?redirect=/pantry', { ...ceremony, ...google })
    expect(link(without.root, 'Continue with Google')).toBeDefined()
    expect(without.root.querySelector('form[action="/api/auth/google/sign-in"]')).toBeNull()
    without.stop()

    pendingInvitation.keep(token)
    const withOne = await mountRoutedApp('/register?redirect=/pantry', { ...ceremony, ...google })
    const form = withOne.root.querySelector<HTMLFormElement>('form[action="/api/auth/google/sign-in"]')!
    expect(form.method).toBe('post')
    expect(Object.fromEntries(new FormData(form))).toEqual({ returnUrl: '/pantry', invitation: token })
    expect(form.querySelector('button[type="submit"]')?.textContent).toContain('Continue with Google')
    expect(link(withOne.root, 'Continue with Google')).toBeUndefined()
    withOne.stop()
  })
})
