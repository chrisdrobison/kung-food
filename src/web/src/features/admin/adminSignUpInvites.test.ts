import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

type Invite = { id: string; email: string | null; madeBy: string; createdAt: string; expiresAt: string }

const apps: { unmount(): void }[] = []
let invites: Invite[]
let canEmail: boolean
let made: { id: string; token: string; expiresAt: string; emailed: boolean }
let requests: { method: string; path: string; body: unknown }[]

const cy: Invite = { id: 'i-1', email: 'cy@example.com', madeBy: 'Ana', createdAt: '2026-12-19T12:00:00Z', expiresAt: '2027-01-02T12:00:00Z' }
const anyone: Invite = { id: 'i-2', email: null, madeBy: 'Ben', createdAt: '2026-12-19T13:00:00Z', expiresAt: '2027-01-02T13:00:00Z' }

const open = async (extra: Record<string, (request: Request) => Response | Promise<Response>> = {}) => {
  const app = await mountRoutedApp(
    '/admin/sign-ups',
    {
      'GET /api/auth/me': () => Response.json({ ...cook, isInstanceAdmin: true }),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/admin/sign-ups': () => Response.json({ mode: 'inviteOnly' }),
      'GET /api/admin/sign-up-invites': () => Response.json({ invites, canEmail }),
      'POST /api/admin/sign-up-invites': async (request) => {
        const body = (await request.json()) as { email?: string }
        requests.push({ method: 'POST', path: '/api/admin/sign-up-invites', body })
        invites = [...invites, { id: made.id, email: body.email ?? null, madeBy: 'Ana', createdAt: '2026-12-20T09:00:00Z', expiresAt: made.expiresAt }]
        return Response.json(made, { status: 201 })
      },
      ...extra,
    },
    true,
  )
  apps.push(app)
  return app
}

const findAllRows = (app: Awaited<ReturnType<typeof open>>) => [...app.root.querySelectorAll('[data-sign-up-invite]')]
const fields = (row: Element | undefined) => [...row!.querySelectorAll('dt, dd')].map((e) => readText(e))
const section = (app: Awaited<ReturnType<typeof open>>) => app.root.querySelector('[data-sign-up-invites]')!
const checkbox = (app: Awaited<ReturnType<typeof open>>) => section(app).querySelector<HTMLElement>('[role="checkbox"]')

async function openForm(app: Awaited<ReturnType<typeof open>>) {
  app.button('Make a sign-up invite').click()
  await app.settle()
}

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  invites = []
  canEmail = false
  made = { id: 'i-9', token: 'dG9rZW50b2tlbnRva2VudG9rZW50b2tlbnRva2VudG9rZW4', expiresAt: '2027-01-03T09:00:00Z', emailed: false }
  requests = []
})
afterEach(() => apps.splice(0).forEach((app) => app.unmount()))

describe('the Sign-up invites section', () => {
  it('has a heading under the mode, an info popover and an empty line when nothing is open', async () => {
    const app = await open()

    expect(readText(section(app).querySelector('h2'))).toBe('Sign-up invites')
    expect(readText(section(app))).toContain('No open invites.')
    expect(findAllRows(app)).toHaveLength(0)
    section(app).querySelector<HTMLButtonElement>('[data-info]')!.click()
    await vi.waitFor(() =>
      expect(readText(document.body.querySelector('[data-info-content]'))).toBe(
        'A link that lets one new person make an account and a household of their own, even when sign-ups are invite only. It works once, for 14 days. If you enter an email, only that address can use it. To add someone to a household that exists, its owner invites them instead.',
      ),
    )
  })

  it('lists each open invite with who it is for, who made it, when it stops working, and Revoke', async () => {
    invites = [cy, anyone]
    const app = await open()

    expect(findAllRows(app)).toHaveLength(2)
    expect(fields(findAllRows(app)[0])).toEqual(['For', 'cy@example.com', 'Made by', 'Ana', 'Stops working', '2 Jan 2027'])
    expect(fields(findAllRows(app)[1])).toEqual(['For', 'Anyone', 'Made by', 'Ben', 'Stops working', '2 Jan 2027'])
    expect(findAllRows(app).map((r) => readText([...r.querySelectorAll('button')].at(-1)))).toEqual(['Revoke', 'Revoke'])
    expect(readText(section(app))).not.toContain('No open invites.')
  })

  it('says so when the invites cannot be loaded', async () => {
    const app = await open({ 'GET /api/admin/sign-up-invites': () => makeProblemResponse(500, 'server-error', 'Something went wrong.') })

    expect(readText(section(app))).toContain('Could not load the sign-up invites.')
    expect(app.root.textContent).toContain('Who can create an account')
  })

  it('makes an invite for anyone and shows its link once with Copy and the warning, the list reloaded', async () => {
    const app = await open()
    await openForm(app)
    app.button('Make invite').click()
    await app.settle()

    expect(requests.map((r) => r.body)).toEqual([{ email: null, sendEmail: false }])
    const field = section(app).querySelector<HTMLInputElement>('[data-sign-up-invite-link]')!
    expect(field.value).toBe(`${window.location.origin}/register#${made.token}`)
    expect(field.readOnly).toBe(true)
    expect(app.button('Copy')).toBeDefined()
    expect(readText(section(app))).toContain("Copy this link now. It won't be shown again.")
    expect(findAllRows(app)).toHaveLength(1)
    expect(fields(findAllRows(app)[0])?.slice(0, 2)).toEqual(['For', 'Anyone'])
  })

  it('binds an invite to the typed email', async () => {
    const app = await open()
    await openForm(app)
    expect(app.input('Email (optional)')).not.toBeNull()
    app.type(app.input('Email (optional)'), ' cy@example.com ')
    app.button('Make invite').click()
    await app.settle()

    expect(requests.map((r) => r.body)).toEqual([{ email: 'cy@example.com', sendEmail: false }])
    expect(fields(findAllRows(app)[0]).slice(0, 2)).toEqual(['For', 'cy@example.com'])
  })

  it('offers to email the link only when the server sends email and an email is typed', async () => {
    const without = await open()
    await openForm(without)
    without.type(without.input('Email (optional)'), 'cy@example.com')
    await without.settle()
    expect(checkbox(without)).toBeNull()

    canEmail = true
    const withMail = await open()
    await openForm(withMail)
    expect(checkbox(withMail)).toBeNull()
    withMail.type(withMail.input('Email (optional)'), 'cy@example.com')
    await withMail.settle()
    expect(readText(section(withMail))).toContain('Email the link')
    expect(checkbox(withMail)).not.toBeNull()
  })

  it('says "Sent to" in a toast when the link was emailed, and still shows the link', async () => {
    canEmail = true
    made = { ...made, emailed: true }
    const app = await open()
    await openForm(app)
    app.type(app.input('Email (optional)'), 'cy@example.com')
    await app.settle()
    checkbox(app)!.click()
    await app.settle()
    app.button('Make invite').click()
    await app.settle()

    expect(requests.map((r) => r.body)).toEqual([{ email: 'cy@example.com', sendEmail: true }])
    await vi.waitFor(() => expect(document.body.textContent).toContain('Sent to cy@example.com.'))
    expect(section(app).querySelector('[data-sign-up-invite-link]')).not.toBeNull()
    expect(section(app).querySelector('[role="status"]')).toBeNull()
  })

  it('warns that the email did not send when it was asked for and was not', async () => {
    canEmail = true
    const app = await open()
    await openForm(app)
    app.type(app.input('Email (optional)'), 'cy@example.com')
    await app.settle()
    checkbox(app)!.click()
    await app.settle()
    app.button('Make invite').click()
    await app.settle()

    expect(readText(section(app).querySelector('[role="status"]'))).toContain("The email didn't send. Copy the link instead.")
    expect(section(app).querySelector('[data-sign-up-invite-link]')).not.toBeNull()
    expect(document.body.textContent).not.toContain('Sent to')
  })

  it('shows the API detail and no link when making fails', async () => {
    const app = await open({
      'POST /api/admin/sign-up-invites': () => makeProblemResponse(400, 'email-invalid', 'Enter an email address such as name@example.com.'),
    })
    await openForm(app)
    app.type(app.input('Email (optional)'), 'nope')
    app.button('Make invite').click()
    await app.settle()

    await expectToast('Enter an email address such as name@example.com.')
    expect(section(app).querySelector('[data-sign-up-invite-link]')).toBeNull()
  })

  it('revokes at once, with no question, and takes the row away', async () => {
    invites = [cy, anyone]
    const app = await open({
      'DELETE /api/admin/sign-up-invites/i-1': () => {
        requests.push({ method: 'DELETE', path: '/api/admin/sign-up-invites/i-1', body: null })
        return new Response(null, { status: 204 })
      },
    })

    ;[...findAllRows(app)[0]!.querySelectorAll('button')].find((b) => b.textContent?.includes('Revoke'))!.click()
    await app.settle()

    expect(requests).toEqual([{ method: 'DELETE', path: '/api/admin/sign-up-invites/i-1', body: null }])
    expect(findAllRows(app)).toHaveLength(1)
    expect(fields(findAllRows(app)[0]).slice(0, 2)).toEqual(['For', 'Anyone'])
    expect(document.querySelector('[role="dialog"]')).toBeNull()
  })

  it('keeps the row and shows the error when revoking fails', async () => {
    invites = [cy]
    const app = await open({
      'DELETE /api/admin/sign-up-invites/i-1': () => makeProblemResponse(404, 'sign-up-invite-not-found', 'There is no open sign-up invite with that id.'),
    })

    ;[...findAllRows(app)[0]!.querySelectorAll('button')].find((b) => b.textContent?.includes('Revoke'))!.click()
    await app.settle()

    expect(findAllRows(app)).toHaveLength(1)
    await expectToast('There is no open sign-up invite with that id.')
  })
})
