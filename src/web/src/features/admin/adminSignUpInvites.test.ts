import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { expectToast, readToasts } from '@/test/toasts'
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
const fields = (row: Element | undefined) => [...row!.querySelectorAll('p')].map((e) => readText(e))
const section = (app: Awaited<ReturnType<typeof open>>) => app.root.querySelector('[data-sign-up-invites]')!
const panel = () => document.body.querySelector<HTMLElement>('[data-sign-up-invite-panel]')?.closest<HTMLElement>('[role="dialog"]') ?? null
const press = (label: string) => [...panel()!.querySelectorAll('button')].find((b) => readText(b) === label)!.click()
const emailField = () => panel()!.querySelector<HTMLInputElement>('input[name="email"]')!
const linkField = () => panel()?.querySelector<HTMLInputElement>('[data-sign-up-invite-link]') ?? null
const checkbox = () => panel()!.querySelector<HTMLElement>('[role="checkbox"]')

async function openForm(app: Awaited<ReturnType<typeof open>>) {
  app.button('Make an invite').click()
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

describe('the open invites', () => {
  it('has a heading under the choice, an info popover and an empty line when nothing is open', async () => {
    const app = await open()

    expect(readText(section(app).querySelector('h2'))).toBe('Open invites')
    expect(readText(section(app))).toContain('No open invites.')
    expect(findAllRows(app)).toHaveLength(0)
    section(app).querySelector<HTMLButtonElement>('[data-info]')!.click()
    await vi.waitFor(() =>
      expect(readText(document.body.querySelector('[data-info-content]'))).toBe(
        'A link that lets one new person make an account and a household of their own, even when sign-ups are invite only. It works once, for 14 days. If you enter an email, only that address can use it. To add someone to a household that exists, its owner invites them instead.',
      ),
    )
  })

  it('lists each open invite with who it is for, until when it works, who made it, and Cancel', async () => {
    invites = [cy, anyone]
    const app = await open()

    expect(findAllRows(app).map(fields)).toEqual([
      ['cy@example.com', 'Works until 2 January 2027, made by Ana'],
      ['Anyone', 'Works until 2 January 2027, made by Ben'],
    ])
    expect(findAllRows(app).map((r) => readText(r.querySelector('button')))).toEqual(['Cancel', 'Cancel'])
    expect(readText(section(app))).not.toContain('No open invites.')
  })

  it('says so when the invites cannot be loaded', async () => {
    const app = await open({ 'GET /api/admin/sign-up-invites': () => makeProblemResponse(500, 'server-error', 'Something went wrong.') })

    expect(readText(section(app))).toContain('Could not load the sign-up invites.')
    expect(app.root.textContent).toContain('Who can create an account')
  })

  it('makes a link for anyone and keeps it in the panel until it is closed, the list having the invite', async () => {
    const app = await open()
    await openForm(app)
    expect(readText(panel())).toContain('One new person can use it, for 14 days. They get a household of their own.')
    press('Make the link')
    await app.settle()

    expect(requests.map((r) => r.body)).toEqual([{ email: null, sendEmail: false }])
    expect(linkField()!.value).toBe(`${window.location.origin}/register#${made.token}`)
    expect(linkField()!.readOnly).toBe(true)
    expect(readText(panel())).toContain('Copy')
    expect(readText(panel())).toContain("Copy this link now. It won't be shown again.")
    expect(findAllRows(app).map(fields)).toEqual([['Anyone', 'Works until 3 January 2027, made by Ana']])

    press('Done')
    await vi.waitFor(() => expect(panel()).toBeNull())
    await openForm(app)
    expect(linkField()).toBeNull()
  })

  it('binds an invite to the typed email', async () => {
    const app = await open()
    await openForm(app)
    app.type(emailField(), ' cy@example.com ')
    press('Make the link')
    await app.settle()

    expect(requests.map((r) => r.body)).toEqual([{ email: 'cy@example.com', sendEmail: false }])
    expect(fields(findAllRows(app)[0])[0]).toBe('cy@example.com')
  })

  it('offers to email the link only when the server sends email and an email is typed', async () => {
    const without = await open()
    await openForm(without)
    without.type(emailField(), 'cy@example.com')
    await without.settle()
    expect(checkbox()).toBeNull()
    without.unmount()
    apps.pop()
    document.body.innerHTML = ''

    canEmail = true
    const withMail = await open()
    await openForm(withMail)
    expect(checkbox()).toBeNull()
    withMail.type(emailField(), 'cy@example.com')
    await withMail.settle()
    expect(readText(panel())).toContain('Email the link')
    expect(checkbox()).not.toBeNull()
  })

  it('says "Sent to" in a toast when the link was emailed, and still shows the link', async () => {
    canEmail = true
    made = { ...made, emailed: true }
    const app = await open()
    await openForm(app)
    app.type(emailField(), 'cy@example.com')
    await app.settle()
    checkbox()!.click()
    await app.settle()
    press('Make the link')
    await app.settle()

    expect(requests.map((r) => r.body)).toEqual([{ email: 'cy@example.com', sendEmail: true }])
    await vi.waitFor(() => expect(document.body.textContent).toContain('Sent to cy@example.com.'))
    expect(linkField()).not.toBeNull()
    expect(panel()!.querySelector('[role="status"]')).toBeNull()
  })

  it('warns that the email did not send when it was asked for and was not', async () => {
    canEmail = true
    const app = await open()
    await openForm(app)
    app.type(emailField(), 'cy@example.com')
    await app.settle()
    checkbox()!.click()
    await app.settle()
    press('Make the link')
    await app.settle()

    expect(readText(panel()!.querySelector('[role="status"]'))).toContain("The email didn't send. Copy the link instead.")
    expect(linkField()).not.toBeNull()
  })

  it('shows the API detail and no link when making fails', async () => {
    const app = await open({
      'POST /api/admin/sign-up-invites': () => makeProblemResponse(400, 'email-invalid', 'Enter an email address such as name@example.com.'),
    })
    await openForm(app)
    app.type(emailField(), 'nope')
    press('Make the link')
    await app.settle()

    await expectToast('Enter an email address such as name@example.com.')
    expect(linkField()).toBeNull()
  })

  it('cancels at once, with no question, and takes the row away', async () => {
    invites = [cy, anyone]
    const app = await open({
      'DELETE /api/admin/sign-up-invites/i-1': () => {
        requests.push({ method: 'DELETE', path: '/api/admin/sign-up-invites/i-1', body: null })
        return new Response(null, { status: 204 })
      },
    })

    ;[...findAllRows(app)[0]!.querySelectorAll('button')].find((b) => b.textContent?.includes('Cancel'))!.click()
    await app.settle()

    expect(requests).toEqual([{ method: 'DELETE', path: '/api/admin/sign-up-invites/i-1', body: null }])
    expect(findAllRows(app)).toHaveLength(1)
    expect(fields(findAllRows(app)[0])[0]).toBe('Anyone')
    expect(document.querySelector('[role="dialog"]')).toBeNull()
  })

  it('keeps the row and shows the error when cancelling fails', async () => {
    invites = [cy]
    const app = await open({
      'DELETE /api/admin/sign-up-invites/i-1': () => makeProblemResponse(404, 'sign-up-invite-not-found', 'There is no open sign-up invite with that id.'),
    })

    ;[...findAllRows(app)[0]!.querySelectorAll('button')].find((b) => b.textContent?.includes('Cancel'))!.click()
    await app.settle()

    expect(findAllRows(app)).toHaveLength(1)
    await expectToast('There is no open sign-up invite with that id.')
  })
})

describe('the invite panel', () => {
  /** A server that answers Make the link only once released. */
  async function openWithSlowAnswer(answer: () => Response) {
    let release = () => {}
    const passed = new Promise<void>((resolve) => (release = resolve))
    const app = await open({
      'POST /api/admin/sign-up-invites': async () => {
        await passed
        return answer()
      },
    })
    await openForm(app)
    app.type(emailField(), 'a@x.test')
    await app.settle()
    return { app, release }
  }

  async function makeThenReopen(app: Awaited<ReturnType<typeof open>>) {
    press('Make the link')
    await app.settle()
    panel()!.querySelector<HTMLButtonElement>('button[aria-label="Close"]')!.click()
    await vi.waitFor(() => expect(panel()).toBeNull())
    await openForm(app)
  }

  it('leaves a later panel alone when an answer arrives late, and still lists and says it was sent', async () => {
    canEmail = true
    const { app, release } = await openWithSlowAnswer(() => {
      invites = [cy]
      return Response.json({ ...made, emailed: true }, { status: 201 })
    })
    await makeThenReopen(app)
    app.type(emailField(), 'b@x.test')

    release()

    await expectToast('Sent to a@x.test.')
    await vi.waitFor(() => expect(findAllRows(app)).toHaveLength(1))
    expect(linkField()).toBeNull()
    expect(emailField().value).toBe('b@x.test')
  })

  it('tells of a failure that arrives after it was closed', async () => {
    const { app, release } = await openWithSlowAnswer(() => makeProblemResponse(500, 'server-error', 'It did not work.'))
    await makeThenReopen(app)

    release()

    await expectToast('It did not work.')
  })

  it('keeps a shown link when Make an invite is pressed again', async () => {
    const app = await open()
    await openForm(app)
    press('Make the link')
    await app.settle()

    await openForm(app)

    expect(linkField()?.value).toBe(`${window.location.origin}/register#${made.token}`)
  })

  it.each([
    ['a@x.test', 'Link for a@x.test'],
    ['', 'Link for anyone'],
  ])('says whose link it is for “%s”', async (email, label) => {
    const app = await open()
    await openForm(app)
    app.type(emailField(), email)

    press('Make the link')
    await app.settle()

    expect(readText(panel()!.querySelector(`label[for="${linkField()!.id}"]`))).toBe(label)
  })
})

describe('an invite made and then changed', () => {
  async function makeForCy() {
    const app = await open({ 'DELETE /api/admin/sign-up-invites/i-9': () => new Response(null, { status: 204 }) })
    await openForm(app)
    app.type(emailField(), 'cy@example.com')
    press('Make the link')
    await app.settle()
    return app
  }

  it('closes the panel showing its link when it is cancelled in the list', async () => {
    const app = await makeForCy()

    ;[...findAllRows(app)[0]!.querySelectorAll('button')].at(-1)!.click()

    await vi.waitFor(() => expect(panel()).toBeNull())
  })

  async function makeWithEmailThatDoesNotSend(answer: () => Response, leave: (app: Awaited<ReturnType<typeof open>>) => Promise<void>) {
    canEmail = true
    let release = () => {}
    const passed = new Promise<void>((resolve) => (release = resolve))
    const app = await open({ 'POST /api/admin/sign-up-invites': async () => (await passed, answer()) })
    await openForm(app)
    app.type(emailField(), 'cy@example.com')
    await app.settle()
    checkbox()!.click()
    await app.settle()
    press('Make the link')
    await app.settle()
    await leave(app)
    release()
  }
  const close = async () => {
    panel()!.querySelector<HTMLButtonElement>('button[aria-label="Close"]')!.click()
    await vi.waitFor(() => expect(panel()).toBeNull())
  }

  it('tells of an email that did not send when the panel was closed meanwhile', async () => {
    await makeWithEmailThatDoesNotSend(() => Response.json(made, { status: 201 }), close)

    await expectToast("The email to cy@example.com didn't send. Cancel the invite and make a new one.")
  })

  it('tells of a failure that arrives after the page was left', async () => {
    await makeWithEmailThatDoesNotSend(
      () => makeProblemResponse(500, 'server-error', 'It did not work.'),
      async (app) => {
        await app.router.push('/admin/limits')
        await app.settle()
      },
    )

    await vi.waitFor(() => expect(readToasts()).toContain('It did not work.'))
  })

  it('shows the list again once it can be read after a failure', async () => {
    let fail = false
    const app = await open({ 'GET /api/admin/sign-up-invites': () => (fail ? makeProblemResponse(500, 'x', 'x') : Response.json({ invites, canEmail })) })
    fail = true
    await openForm(app)
    press('Make the link')
    await app.settle()
    expect(readText(section(app))).toContain('Could not load the sign-up invites.')
    press('Done')
    await vi.waitFor(() => expect(panel()).toBeNull())

    fail = false
    await openForm(app)
    press('Make the link')
    await app.settle()

    expect(readText(section(app))).not.toContain('Could not load')
    expect(findAllRows(app)).toHaveLength(2)
  })
})

describe('cancelling another invite', () => {
  it('leaves the panel and its link alone', async () => {
    invites = [cy]
    const app = await open({ 'DELETE /api/admin/sign-up-invites/i-1': () => new Response(null, { status: 204 }) })
    await openForm(app)
    press('Make the link')
    await app.settle()

    ;[...findAllRows(app)[0]!.querySelectorAll('button')].at(-1)!.click()
    await app.settle()

    expect(findAllRows(app)).toHaveLength(1)
    expect(linkField()?.value).toBe(`${window.location.origin}/register#${made.token}`)
  })

  it('tells of a refusal that arrives after the page was left', async () => {
    invites = [cy]
    let release = () => {}
    const passed = new Promise<void>((resolve) => (release = resolve))
    const app = await open({
      'DELETE /api/admin/sign-up-invites/i-1': async () => (await passed, makeProblemResponse(500, 'server-error', 'Not cancelled.')),
    })
    findAllRows(app)[0]!.querySelector('button')!.click()
    await app.settle()
    await app.router.push('/admin/limits')

    release()

    await expectToast('Not cancelled.')
  })
})
