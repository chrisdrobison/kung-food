import 'fake-indexeddb/auto'
import { enableAutoUnmount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { pendingInvitation, pendingSignUpInvite } from '@/features/invitations/pendingInvitation'
import { expectToast } from '@/test/toasts'

// A page left mounted would go on listening to the window, and ask through the next test's API.
enableAutoUnmount(afterEach)

let browser: ReturnType<typeof stubPasskeyBrowser>

const ceremony = {
  'POST /api/auth/register/begin': () => Response.json({ challenge: 'BAUG' }),
  'POST /api/auth/register/finish': () => Response.json(cook),
}

beforeEach(() => {
  localStorage.clear()
  sessionStorage.clear()
  pendingInvitation.forget()
  pendingSignUpInvite.forget()
  browser = stubPasskeyBrowser()
})
afterEach(() => browser.restore())

async function fillIn(app: Awaited<ReturnType<typeof mountRoutedApp>>, email = 'cook@example.com', name = 'Cook') {
  app.type(app.input('Email'), email)
  app.type(app.input('Your name'), name)
  app.button('Create it with a passkey').click()
  await app.settle()
}

const readDescribedBy = (input: HTMLElement) =>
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
    app.button('Create it with a passkey').click()
    await app.settle()

    const email = app.input('Email')
    const name = app.input('Your name')
    expect(email.getAttribute('aria-invalid')).toBe('true')
    expect(readDescribedBy(email)).toContain('Enter your email address.')
    expect(name.getAttribute('aria-invalid')).toBe('true')
    expect(readDescribedBy(name)).toContain('Enter the name your household calls you.')
    expect(document.activeElement).toBe(email)
    expect(app.requests.filter((r) => r.url.includes('/register/'))).toHaveLength(0)
    app.stop()
  })

  it('focuses the name when only the name is missing', async () => {
    const app = await mountRoutedApp('/register', ceremony)
    app.type(app.input('Email'), 'cook@example.com')
    app.button('Create it with a passkey').click()
    await app.settle()
    expect(document.activeElement).toBe(app.input('Your name'))
    app.stop()
  })

  it('says an email is taken on the email field, with the API detail', async () => {
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      'POST /api/auth/register/begin': () => makeProblemResponse(409, 'email-taken', 'An account already uses that email.'),
    })
    await fillIn(app)

    const email = app.input('Email')
    expect(email.getAttribute('aria-invalid')).toBe('true')
    expect(readDescribedBy(email)).toContain('An account already uses that email.')
    expect(document.activeElement).toBe(email)
    expect(browser.create).not.toHaveBeenCalled()
    expect(app.where().name).toBe('register')
    app.stop()
  })

  it('clears a stale message when the person tries again', async () => {
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      'POST /api/auth/register/begin': () => makeProblemResponse(409, 'email-taken', 'An account already uses that email.'),
    })
    await fillIn(app)
    app.type(app.input('Email'), '')
    app.button('Create it with a passkey').click()
    await app.settle()
    expect(app.root.textContent).not.toContain('An account already uses that email.')
    app.stop()
  })

  it('shows a rejected passkey in a toast', async () => {
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      'POST /api/auth/register/finish': () =>
        makeProblemResponse(400, 'passkey-rejected', 'That passkey could not be verified. Try again.'),
    })
    await fillIn(app)

    await expectToast('That passkey could not be verified. Try again.')
    app.stop()
  })

  it('says so in words when the person cancels the passkey prompt, and keeps what they typed', async () => {
    browser.create.mockRejectedValueOnce(new DOMException('dismissed', 'NotAllowedError'))
    const app = await mountRoutedApp('/register', ceremony)
    await fillIn(app)

    await expectToast(/closed or timed out/)
    expect(app.root.textContent).not.toContain('NotAllowedError')
    expect(app.input('Email').value).toBe('cook@example.com')
    app.stop()
  })

  it('starts with the password, says why, and offers no passkey when the browser has none', async () => {
    browser.restore()
    const app = await mountRoutedApp('/register', ceremony)
    expect(app.root.textContent).toContain('This browser cannot use passkeys.')
    expect(app.input('Password')).toBeDefined()
    expect(app.button('Create account')).toBeDefined()
    expect(app.button('Create it with a passkey')).toBeUndefined()
    expect(app.button('Use a passkey instead')).toBeUndefined()
    app.stop()
  })

  it('is one form: the password comes and goes with a button, and what was typed stays', async () => {
    const app = await mountRoutedApp('/register', { ...ceremony, 'POST /api/auth/register/password': () => Response.json(cook) })
    expect(app.root.querySelectorAll('form')).toHaveLength(1)
    expect(app.root.querySelector('input[type="password"]')).toBeNull()
    app.type(app.input('Email'), 'cook@example.com')
    app.type(app.input('Your name'), 'Cook')

    app.button('Use a password instead').click()
    await app.settle()
    expect(app.root.textContent).toContain('At least 12 characters.')
    expect(app.button('Create it with a passkey')).toBeUndefined()
    expect(app.input('Email').value).toBe('cook@example.com')
    expect(app.input('Your name').value).toBe('Cook')

    app.button('Use a passkey instead').click()
    await app.settle()
    expect(app.root.querySelector('input[type="password"]')).toBeNull()

    app.button('Use a password instead').click()
    await app.settle()
    app.type(app.input('Password'), 'correct horse battery')
    app.button('Create account').click()
    await app.settle()
    const request = app.requests.find((r) => r.url.endsWith('/register/password'))!
    expect(await request.json()).toEqual({ email: 'cook@example.com', displayName: 'Cook', password: 'correct horse battery' })
    expect(browser.create).not.toHaveBeenCalled()
    app.stop()
  })

  it('switches the ways off while offline, keeps what was typed, and Try again brings them back', async () => {
    let reachable = false
    const offline = () => {
      throw new TypeError('Failed to fetch')
    }
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      'GET /api/auth/me': () => (reachable ? makeProblemResponse(401, 'unauthorised', 'Sign in.') : offline()),
      'GET /api/auth/providers': () => (reachable ? Response.json({ google: true }) : offline()),
      'GET /api/auth/sign-ups': () => (reachable ? Response.json({ inviteOnly: false }) : offline()),
    })
    expect(app.root.querySelector('[role="status"]')?.textContent).toContain('You are offline. Creating an account needs a connection.')
    expect(app.button('Create it with a passkey').disabled).toBe(true)
    app.type(app.input('Email'), 'cook@example.com')

    reachable = true
    app.button('Try again').click()
    await vi.waitFor(() => expect(app.button('Create it with a passkey').disabled).toBe(false))
    expect(app.input('Email').value).toBe('cook@example.com')
    app.stop()
  })

  it('asks again whether sign-ups are open when the connection returns', async () => {
    let reachable = false
    const offline = () => {
      throw new TypeError('Failed to fetch')
    }
    const app = await mountRoutedApp('/register', {
      'GET /api/auth/me': () => (reachable ? makeProblemResponse(401, 'unauthorised', 'Sign in.') : offline()),
      'GET /api/auth/sign-ups': () => (reachable ? Response.json({ inviteOnly: true }) : offline()),
    })

    reachable = true
    app.button('Try again').click()
    await vi.waitFor(() => expect(app.root.querySelector('h1')?.textContent).toBe('This server is invite only'))
    app.stop()
  })

  it('offers Continue with Google, carrying where the person was going, only when the server has it', async () => {
    const buildGoogleRoutes = (available: boolean) => ({
      ...ceremony,
      'GET /api/auth/providers': () => Response.json({ google: available }),
    })
    const find = (root: HTMLElement) =>
      [...root.querySelectorAll('a')].find((a) => a.textContent?.includes('Continue with Google'))

    const offered = await mountRoutedApp('/register?redirect=/pantry', buildGoogleRoutes(true))
    expect(find(offered.root)?.getAttribute('href')).toBe('/api/auth/google/sign-in?returnUrl=%2Fpantry')
    offered.stop()

    const withheld = await mountRoutedApp('/register', buildGoogleRoutes(false))
    expect(find(withheld.root)).toBeUndefined()
    withheld.stop()
  })

  it('adds Google and the sign-in row together when the server has answered', async () => {
    let answer!: (response: Response) => void
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      'GET /api/auth/providers': () => new Promise<Response>((resolve) => (answer = resolve)),
    })
    const readControls = () => [...app.root.querySelectorAll('a, button')].map((control) => control.textContent?.trim())
    expect(readControls()).toEqual(['Create it with a passkey', 'Use a password instead'])

    answer(Response.json({ google: true }))
    await vi.waitFor(() =>
      expect(readControls()).toEqual(['Create it with a passkey', 'Use a password instead', 'Continue with Google', 'Sign in']),
    )
    app.stop()
  })

  it('gives the heading the focus when the offline notice goes after Try again', async () => {
    let reachable = false
    const offline = () => {
      throw new TypeError('Failed to fetch')
    }
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      'GET /api/auth/me': () => (reachable ? makeProblemResponse(401, 'unauthorised', 'Sign in.') : offline()),
    })

    reachable = true
    app.button('Try again').click()
    await vi.waitFor(() => expect(app.root.querySelector('[role="status"]')).toBeNull())
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('h1')))
    app.stop()
  })

  it('sends a new account that was going nowhere in particular to the welcome page', async () => {
    const app = await mountRoutedApp('/register', ceremony)
    await fillIn(app)
    await vi.waitFor(() => expect(app.where().name).toBe('welcome'))
    app.stop()
  })

  it('links to sign-in', async () => {
    const app = await mountRoutedApp('/register?redirect=/pantry', ceremony)
    const link = [...app.root.querySelectorAll('a')].find((a) => a.textContent?.includes('Sign in'))!
    expect(link.getAttribute('href')).toBe('/sign-in?redirect=/pantry')
    app.stop()
  })

  describe('with a password', () => {
    const password = (answer: () => Response) => ({ ...ceremony, 'POST /api/auth/register/password': answer })

    async function choosePassword(app: Awaited<ReturnType<typeof mountRoutedApp>>) {
      app.button('Use a password instead')?.click()
      await app.settle()
    }

    async function create(app: Awaited<ReturnType<typeof mountRoutedApp>>, typed = 'correct horse battery') {
      await choosePassword(app)
      app.type(app.input('Email'), 'cook@example.com')
      app.type(app.input('Your name'), 'Cook')
      app.type(app.input('Password'), typed)
      app.button('Create account').click()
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
      await choosePassword(app)
      const field = app.input('Password')
      expect(field.type).toBe('password')
      expect(field.getAttribute('autocomplete')).toBe('new-password')
      expect(app.root.textContent).toContain('At least 12 characters.')
      app.stop()
    })

    it('asks for the email and name before it sends anything', async () => {
      const app = await mountRoutedApp('/register', password(() => Response.json(cook)))
      await choosePassword(app)
      app.type(app.input('Password'), 'correct horse battery')
      app.button('Create account').click()
      await app.settle()

      expect(app.input('Email').getAttribute('aria-invalid')).toBe('true')
      expect(app.requests.some((r) => r.url.endsWith('/register/password'))).toBe(false)
      app.stop()
    })

    it('asks for a password before it sends anything', async () => {
      const app = await mountRoutedApp('/register', password(() => Response.json(cook)))
      await create(app, '')

      expect(readDescribedBy(app.input('Password'))).toContain('Enter your password.')
      expect(document.activeElement).toBe(app.input('Password'))
      expect(app.requests.some((r) => r.url.endsWith('/register/password'))).toBe(false)
      app.stop()
    })

    it('ties the length refusal to the password field and focuses it', async () => {
      const app = await mountRoutedApp(
        '/register',
        password(() => makeProblemResponse(400, 'password-invalid', 'A password has 12 to 128 characters.')),
      )
      await create(app, 'short')

      const field = app.input('Password')
      expect(field.getAttribute('aria-invalid')).toBe('true')
      expect(readDescribedBy(field)).toContain('A password has 12 to 128 characters.')
      expect(document.activeElement).toBe(field)
      app.stop()
    })

    it('ties a taken email to the email field', async () => {
      const app = await mountRoutedApp(
        '/register',
        password(() => makeProblemResponse(409, 'email-taken', 'An account already uses that email.')),
      )
      await create(app)

      expect(app.input('Email').getAttribute('aria-invalid')).toBe('true')
      app.stop()
    })

    it('stays usable when the browser has no passkeys', async () => {
      browser.restore()
      const app = await mountRoutedApp('/register', password(() => Response.json(cook)))
      expect(app.button('Create account').disabled).toBe(false)
      expect(app.root.textContent).not.toContain('Open Kung Food')
      await create(app)
      await vi.waitFor(() => expect(app.where().name).toBe('welcome'))
      app.stop()
    })
  })
})

describe('register page on a server that may be invite only', () => {
  const token = 'dG9rZW50b2tlbnRva2VudG9rZW50b2tlbnRva2VudG9rZW4'
  const maple = { id: '11111111-0000-4000-8000-000000000002', name: 'Maple Street', role: 'Member' }
  const status = (inviteOnly: boolean) => ({ 'GET /api/auth/sign-ups': () => Response.json({ inviteOnly }) })
  const joined = { 'GET /api/households': () => Response.json([maple]) }
  const closedNotice = 'This server is invite only'
  const link = (root: HTMLElement, label: string) => [...root.querySelectorAll('a')].find((a) => a.textContent?.includes(label))

  it('shows no form, and a way to sign in, when the server is invite only and nobody holds an invitation', async () => {
    const app = await mountRoutedApp('/register?redirect=/pantry', { ...ceremony, ...status(true) })

    expect(app.root.querySelector('h1')?.textContent).toBe(closedNotice)
    expect(app.root.textContent).toContain('Ask someone who uses it for an invitation.')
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

  it('sends the invitation with a passkey, forgets it, chooses the joined household and goes to Tonight', async () => {
    pendingInvitation.keep(token)
    const app = await mountRoutedApp('/register?redirect=/households/join', { ...ceremony, ...joined })
    await fillIn(app)

    const begin = app.requests.find((r) => r.url.endsWith('/register/begin'))!
    const finish = app.requests.find((r) => r.url.endsWith('/register/finish'))!
    expect(await begin.json()).toEqual({ email: 'cook@example.com', displayName: 'Cook', invitation: token })
    expect(finish.headers.get('X-KF-Invitation')).toBe(token)
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/'))
    expect(pendingInvitation.read()).toBeNull()
    app.stop()
  })

  it('sends the invitation with a password and forgets it', async () => {
    pendingInvitation.keep(token)
    const app = await mountRoutedApp('/register', { ...ceremony, ...joined, 'POST /api/auth/register/password': () => Response.json(cook) })
    app.button('Use a password instead').click()
    await app.settle()
    app.type(app.input('Email'), 'cook@example.com')
    app.type(app.input('Your name'), 'Cook')
    app.type(app.input('Password'), 'correct horse battery')
    app.button('Create account').click()
    await app.settle()

    const request = app.requests.find((r) => r.url.endsWith('/register/password'))!
    expect(await request.json()).toEqual({
      email: 'cook@example.com',
      displayName: 'Cook',
      password: 'correct horse battery',
      invitation: token,
    })
    await vi.waitFor(() => expect(app.where().fullPath).toBe('/'))
    expect(pendingInvitation.read()).toBeNull()
    app.stop()
  })

  it('forgets an invitation the server cannot use and says so above the form', async () => {
    pendingInvitation.keep(token)
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      ...status(false),
      'POST /api/auth/register/begin': () => makeProblemResponse(404, 'invitation-not-usable', 'That invitation cannot be used.'),
    })
    await fillIn(app)

    expect(pendingInvitation.read()).toBeNull()
    const alert = app.root.querySelector('[role="alert"]')!
    expect(alert.textContent).toContain("This invitation can't be used.")
    expect(app.root.querySelector('form')).not.toBeNull()
    expect(browser.create).not.toHaveBeenCalled()
    app.stop()
  })

  it('stops sending a refused invitation with Continue with Google', async () => {
    pendingInvitation.keep(token)
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      ...status(false),
      'GET /api/auth/providers': () => Response.json({ google: true }),
      'POST /api/auth/register/begin': () => makeProblemResponse(404, 'invitation-not-usable', 'That invitation cannot be used.'),
    })
    expect(app.root.querySelector('form[action="/api/auth/google/sign-in"]')).not.toBeNull()

    await fillIn(app)

    expect(app.root.querySelector('form[action="/api/auth/google/sign-in"]')).toBeNull()
    expect(link(app.root, 'Continue with Google')).toBeDefined()
    app.stop()
  })

  it('shows the invite-only screen under that message when the invitation cannot be used and the server is closed', async () => {
    pendingInvitation.keep(token)
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      ...status(true),
      'POST /api/auth/register/begin': () => makeProblemResponse(404, 'invitation-not-usable', 'That invitation cannot be used.'),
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
      'POST /api/auth/register/begin': () => makeProblemResponse(403, 'sign-ups-closed', 'Ask someone on this server for an invitation.'),
    })
    await fillIn(app)

    expect(app.root.querySelector('h1')?.textContent).toBe(closedNotice)
    expect(app.root.querySelector('form')).toBeNull()
    app.stop()
  })

  const inviteToken = 'c2lnbnVwaW52aXRldG9rZW5zaWdudXBpbnZpdGV0b2s'
  const signedOut = () => makeProblemResponse(401, 'unauthorised', 'Sign in.')
  const unreachable = () => {
    throw new TypeError('Failed to fetch')
  }

  it.each([
    [
      'the server is invite only',
      '/register',
      'GET /api/auth/sign-ups',
      () => Response.json({ inviteOnly: true }),
      closedNotice,
    ],
    [
      'the sign-up invite is dead',
      `/register#${inviteToken}`,
      'POST /api/auth/sign-up-invites/check',
      () => makeProblemResponse(404, 'invitation-not-usable', 'That invitation cannot be used.'),
      "This invitation can't be used.",
    ],
  ])('keeps what the newest question said when an older one fails late and %s', async (_case, path, question, answer, heading) => {
    let reachable = false
    let failEarlier!: (error: unknown) => void
    const app = await mountRoutedApp(path, {
      'GET /api/auth/me': () => (reachable ? signedOut() : unreachable()),
      [question]: () => (reachable ? answer() : new Promise<Response>((_, reject) => (failEarlier = reject))),
    })
    reachable = true
    window.dispatchEvent(new Event('online'))
    await vi.waitFor(() => expect(app.root.querySelector('h1')?.textContent).toBe(heading))

    failEarlier(new TypeError('Failed to fetch'))
    await app.settle()

    expect(app.root.querySelector('h1')?.textContent).toBe(heading)
    expect(app.root.querySelector('form')).toBeNull()
    app.stop()
  })

  it.each([
    ['closed', undefined, 'GET /api/auth/sign-ups', 403, 'sign-ups-closed', closedNotice],
    [
      'on a dead sign-up invite',
      inviteToken,
      'POST /api/auth/sign-up-invites/check',
      404,
      'invitation-not-usable',
      "This invitation can't be used.",
    ],
  ])('stays %s after a refused submit when an older question answers open', async (_case, invite, question, code, problem, heading) => {
    if (invite) pendingSignUpInvite.keep(invite)
    const open = () => (invite ? new Response(null, { status: 204 }) : Response.json({ inviteOnly: false }))
    let reachable = true
    let submitted = false
    let refuse!: (response: Response) => void
    let answerOpen!: (response: Response) => void
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      'GET /api/auth/me': () => (reachable ? signedOut() : unreachable()),
      [question]: () => (submitted ? new Promise<Response>((resolve) => (answerOpen = resolve)) : open()),
      'POST /api/auth/register/begin': () => new Promise<Response>((resolve) => (refuse = resolve)),
    })
    await fillIn(app)
    await vi.waitFor(() => expect(refuse).toBeDefined())
    submitted = true
    for (const event of ['offline', 'online']) {
      reachable = event === 'online'
      window.dispatchEvent(new Event(event))
      await app.settle()
    }
    await vi.waitFor(() => expect(answerOpen).toBeDefined())

    refuse(makeProblemResponse(code, problem, 'No.'))
    await vi.waitFor(() => expect(app.root.querySelector('h1')?.textContent).toBe(heading))
    answerOpen(open())
    await app.settle()

    expect(app.root.querySelector('h1')?.textContent).toBe(heading)
    expect(app.root.querySelector('form')).toBeNull()
    app.stop()
  })

  it('says once that the invitation cannot be used when both kinds are dead', async () => {
    pendingInvitation.keep(token)
    pendingSignUpInvite.keep(inviteToken)
    const dead = () => makeProblemResponse(404, 'invitation-not-usable', 'That invitation cannot be used.')
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      'POST /api/auth/sign-up-invites/check': dead,
      'POST /api/auth/register/begin': dead,
    })
    await fillIn(app)

    await vi.waitFor(() => expect(app.root.querySelector('form')).toBeNull())
    expect(app.root.textContent?.split("This invitation can't be used.")).toHaveLength(2)
    app.stop()
  })

  it.each([
    ['the server is found closed', undefined, 403, 'sign-ups-closed', closedNotice],
    ['the sign-up invite turns out dead', inviteToken, 404, 'invitation-not-usable', "This invitation can't be used."],
  ])('gives the heading the focus when %s on submit', async (_case, invite, code, problem, heading) => {
    if (invite) pendingSignUpInvite.keep(invite)
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      ...status(false),
      'POST /api/auth/sign-up-invites/check': () => new Response(null, { status: 204 }),
      'POST /api/auth/register/begin': () => makeProblemResponse(code, problem, 'No.'),
    })
    await fillIn(app)

    const h1 = app.root.querySelector('h1')!
    expect(h1.textContent).toBe(heading)
    await vi.waitFor(() => expect(document.activeElement).toBe(h1))
    app.stop()
  })

  it('uses a waiting sign-up invite when the household invitation is refused on an invite-only server', async () => {
    pendingInvitation.keep(token)
    pendingSignUpInvite.keep(inviteToken)
    const app = await mountRoutedApp('/register', {
      ...ceremony,
      ...status(true),
      'POST /api/auth/sign-up-invites/check': () => new Response(null, { status: 204 }),
      'POST /api/auth/register/begin': () => makeProblemResponse(404, 'invitation-not-usable', 'That invitation cannot be used.'),
    })
    await fillIn(app)

    expect(app.root.querySelector('h1')?.textContent).toBe('Create your account')
    expect(app.root.querySelector('form')).not.toBeNull()
    expect(pendingSignUpInvite.read()).toBe(inviteToken)
    app.stop()
  })

  it('goes to Tonight when the connection drops during the passkey prompt of an invited person', async () => {
    pendingInvitation.keep(token)
    let reachable = true
    let finish!: (response: Response) => void
    let listHouseholds!: (response: Response) => void
    const app = await mountRoutedApp('/register?redirect=/households/join', {
      ...ceremony,
      'GET /api/auth/me': () => (reachable ? signedOut() : unreachable()),
      'POST /api/auth/register/finish': () => new Promise<Response>((resolve) => (finish = resolve)),
      'GET /api/households': () => new Promise<Response>((resolve) => (listHouseholds = resolve)),
    })
    await fillIn(app)
    await vi.waitFor(() => expect(finish).toBeDefined())
    reachable = false
    window.dispatchEvent(new Event('offline'))
    await app.settle()

    const visited: string[] = []
    app.router.afterEach((to) => void visited.push(to.fullPath))
    finish(Response.json(cook))
    await vi.waitFor(() => expect(listHouseholds).toBeDefined())
    await app.settle()
    listHouseholds(Response.json([maple]))

    await vi.waitFor(() => expect(app.where().fullPath).toBe('/'))
    expect(visited).not.toContain('/households/join')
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
