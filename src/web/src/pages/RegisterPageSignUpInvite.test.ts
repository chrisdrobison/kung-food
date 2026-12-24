import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { pendingInvitation, pendingSignUpInvite } from '@/features/invitations/pendingInvitation'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'

let browser: ReturnType<typeof stubPasskeyBrowser>

const token = 'c2lnbnVwaW52aXRldG9rZW5zaWdudXBpbnZpdGV0b2s'
const household = 'aG91c2Vob2xkaW52aXRhdGlvbmhvdXNlaG9sZGludml'
const live = { 'POST /api/auth/sign-up-invites/check': () => new Response(null, { status: 204 }) }
const dead = {
  'POST /api/auth/sign-up-invites/check': () => makeProblemResponse(404, 'invitation-not-usable', 'That invitation cannot be used.'),
}
const inviteOnly = { 'GET /api/auth/sign-ups': () => Response.json({ inviteOnly: true }) }
const ceremony = {
  'POST /api/auth/register/begin': () => Response.json({ challenge: 'BAUG' }),
  'POST /api/auth/register/finish': () => Response.json(cook),
  'POST /api/auth/register/password': () => Response.json(cook),
}
const text = (root: HTMLElement) => root.textContent?.replace(/\s+/g, ' ')
const readDescribedBy = (input: HTMLElement) =>
  input
    .getAttribute('aria-describedby')!
    .split(' ')
    .map((id) => document.getElementById(id)?.textContent?.trim())

type App = Awaited<ReturnType<typeof mountRoutedApp>>

async function fillIn(app: App) {
  app.type(app.input('Email'), 'cook@example.com')
  app.type(app.input('Your name'), 'Cook')
  app.button('Create it with a passkey').click()
  await app.settle()
}

beforeEach(() => {
  localStorage.clear()
  sessionStorage.clear()
  pendingInvitation.forget()
  pendingSignUpInvite.forget()
  browser = stubPasskeyBrowser()
})
afterEach(() => browser.restore())

describe('register page opened from a sign-up invite link', () => {
  it('moves the token out of the address into storage and asks whether it works', async () => {
    const app = await mountRoutedApp(`/register?redirect=/pantry#${token}`, { ...ceremony, ...live, ...inviteOnly })

    expect(sessionStorage.getItem('kungfood.sign-up-invite')).toBe(token)
    expect(app.where().hash).toBe('')
    expect(app.where().fullPath).toBe('/register?redirect=/pantry')
    const check = app.requests.find((r) => r.url.endsWith('/api/auth/sign-up-invites/check'))!
    expect(await check.clone().json()).toEqual({ token })
    app.stop()
  })

  it('shows the form even when the server is invite only, with no extra text and without asking the mode', async () => {
    const app = await mountRoutedApp(`/register#${token}`, { ...ceremony, ...live, ...inviteOnly })

    expect(app.root.querySelector('h1')?.textContent).toBe('Create your account')
    expect(app.root.querySelector('form')).not.toBeNull()
    expect(text(app.root)).not.toContain('invite')
    expect(app.root.querySelector('[role="alert"]')).toBeNull()
    expect(app.requests.some((r) => r.url.endsWith('/api/auth/sign-ups'))).toBe(false)
    app.stop()
  })

  it('says the invitation cannot be used, shows no form and forgets the token when it is dead', async () => {
    const app = await mountRoutedApp(`/register#${token}`, { ...ceremony, ...dead, ...inviteOnly })

    expect(app.root.querySelector('h1')?.textContent).toBe("This invitation can't be used.")
    expect(text(app.root)).toContain('Ask the person who invited you for a new one.')
    expect(text(app.root)).toContain('Have an account?')
    expect([...app.root.querySelectorAll('a')].find((a) => a.textContent?.trim() === 'Sign in')?.getAttribute('href')).toBe('/sign-in')
    expect(app.root.querySelector('form')).toBeNull()
    expect(pendingSignUpInvite.read()).toBeNull()
    app.stop()
  })

  it('shows the form and keeps the token when the check cannot reach the server', async () => {
    const app = await mountRoutedApp(`/register#${token}`, ceremony)

    expect(app.root.querySelector('form')).not.toBeNull()
    expect(pendingSignUpInvite.read()).toBe(token)
    app.stop()
  })

  it('sends the token with a passkey, and forgets it once the account is made', async () => {
    const app = await mountRoutedApp(`/register#${token}`, { ...ceremony, ...live })
    await fillIn(app)

    const begin = app.requests.find((r) => r.url.endsWith('/register/begin'))!
    const finish = app.requests.find((r) => r.url.endsWith('/register/finish'))!
    expect(await begin.json()).toEqual({ email: 'cook@example.com', displayName: 'Cook', invitation: token })
    expect(finish.headers.get('X-KF-Invitation')).toBe(token)
    await vi.waitFor(() => expect(app.where().name).toBe('welcome'))
    expect(pendingSignUpInvite.read()).toBeNull()
    app.stop()
  })

  it('sends the token with a password', async () => {
    const app = await mountRoutedApp(`/register#${token}`, { ...ceremony, ...live })
    app.button('Use a password instead').click()
    await app.settle()
    app.type(app.input('Email'), 'cook@example.com')
    app.type(app.input('Your name'), 'Cook')
    app.type(app.input('Password'), 'correct horse battery')
    app.button('Create account').click()
    await app.settle()

    const request = app.requests.find((r) => r.url.endsWith('/register/password'))!
    expect((await request.json()).invitation).toBe(token)
    await vi.waitFor(() => expect(app.where().name).toBe('welcome'))
    expect(pendingSignUpInvite.read()).toBeNull()
    app.stop()
  })

  it('sends a waiting household invitation before a sign-up invite', async () => {
    pendingInvitation.keep(household)
    pendingSignUpInvite.keep(token)
    const app = await mountRoutedApp('/register', { ...ceremony, 'GET /api/households': () => Response.json([]) })
    await fillIn(app)

    const begin = app.requests.find((r) => r.url.endsWith('/register/begin'))!
    expect((await begin.json()).invitation).toBe(household)
    expect(app.requests.some((r) => r.url.endsWith('/sign-up-invites/check'))).toBe(false)
    app.stop()
  })

  it('shows the dead-invitation screen and forgets the token when the server refuses it at the end', async () => {
    const app = await mountRoutedApp(`/register#${token}`, {
      ...ceremony,
      ...live,
      'POST /api/auth/register/begin': () => makeProblemResponse(404, 'invitation-not-usable', 'That invitation cannot be used.'),
    })
    await fillIn(app)

    expect(app.root.querySelector('h1')?.textContent).toBe("This invitation can't be used.")
    expect(app.root.querySelector('form')).toBeNull()
    expect(pendingSignUpInvite.read()).toBeNull()
    app.stop()
  })

  it('says the invitation is for another email on the email field and keeps the token', async () => {
    const app = await mountRoutedApp(`/register#${token}`, {
      ...ceremony,
      ...live,
      'POST /api/auth/register/begin': () =>
        makeProblemResponse(403, 'invitation-for-another-email', 'This invitation is for another email address.'),
    })
    await fillIn(app)

    const email = app.input('Email')
    expect(email.getAttribute('aria-invalid')).toBe('true')
    expect(readDescribedBy(email).join(' ')).toContain(
      'This invitation is for another email address. Use the email address the invitation was sent to.',
    )
    expect(document.activeElement).toBe(email)
    expect(pendingSignUpInvite.read()).toBe(token)
    expect(app.root.querySelector('form')).not.toBeNull()
    app.stop()
  })

  it('submits the Continue with Google form with the sign-up invite, and the household invitation first when both wait', async () => {
    const google = { 'GET /api/auth/providers': () => Response.json({ google: true }) }
    const only = await mountRoutedApp(`/register?redirect=/pantry#${token}`, { ...ceremony, ...live, ...google })
    const form = only.root.querySelector<HTMLFormElement>('form[action="/api/auth/google/sign-in"]')!
    expect(Object.fromEntries(new FormData(form))).toEqual({ returnUrl: '/pantry', invitation: token })
    only.stop()

    pendingInvitation.keep(household)
    const both = await mountRoutedApp('/register', { ...ceremony, ...live, ...google })
    const bothForm = both.root.querySelector<HTMLFormElement>('form[action="/api/auth/google/sign-in"]')!
    expect(Object.fromEntries(new FormData(bothForm)).invitation).toBe(household)
    both.stop()
  })
})
