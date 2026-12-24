import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

const apps: { unmount(): void }[] = []
let mode: 'open' | 'inviteOnly'
let saved: unknown[]

const open = async (extra: Record<string, (request: Request) => Response | Promise<Response>> = {}) => {
  const app = await mountRoutedApp(
    '/admin/sign-ups',
    {
      'GET /api/auth/me': () => Response.json({ ...cook, isInstanceAdmin: true }),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/admin/sign-ups': () => Response.json({ mode }),
      'PUT /api/admin/sign-ups': async (request) => {
        const body = (await request.json()) as { mode: typeof mode }
        saved.push(body)
        mode = body.mode
        return new Response(null, { status: 204 })
      },
      ...extra,
    },
    true,
  )
  apps.push(app)
  return app
}

const findAllRadios = (app: Awaited<ReturnType<typeof open>>) => [...app.root.querySelectorAll<HTMLElement>('[role="radio"]')]

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  mode = 'open'
  saved = []
})
afterEach(() => apps.splice(0).forEach((app) => app.unmount()))

describe('the Sign-ups page', () => {
  it('has the heading, the group and each option with its sentence, the current mode chosen', async () => {
    mode = 'inviteOnly'
    const app = await open()

    expect(app.root.querySelector('h1')?.textContent).toBe('Sign-ups')
    expect(readText(app.root)).toContain('Who can create an account')
    expect(app.root.querySelector('[role="radiogroup"]')?.getAttribute('aria-label')).toBe('Who can create an account')
    const labels = findAllRadios(app).map((r) => readText(r.closest('label')))
    expect(labels[0]).toMatch(/^Invite only\s*Only people you or a household owner invite\.$/)
    expect(labels[1]).toMatch(/^Anyone\s*Anyone who opens this server\.$/)
    expect(findAllRadios(app).map((r) => r.getAttribute('aria-checked'))).toEqual(['true', 'false'])
  })

  it('explains in an info popover that household invitations still work', async () => {
    const app = await open()

    app.root.querySelector<HTMLButtonElement>('[data-info]')!.click()
    await vi.waitFor(() =>
      expect(readText(document.body.querySelector('[data-info-content]'))).toBe(
        'Choose Invite only to keep strangers off your server. Household owners can still invite people into their own household, and you can make invites of your own below.',
      ),
    )
  })

  it('saves at once when Invite only is chosen and says so in a toast', async () => {
    const app = await open()

    findAllRadios(app)[0]!.click()
    await app.settle()

    expect(saved).toEqual([{ mode: 'inviteOnly' }])
    expect(findAllRadios(app).map((r) => r.getAttribute('aria-checked'))).toEqual(['true', 'false'])
    await vi.waitFor(() => expect(document.body.textContent).toContain('Sign-ups are invite only.'))
  })

  it('saves at once when Anyone is chosen and says so in a toast', async () => {
    mode = 'inviteOnly'
    const app = await open()

    findAllRadios(app)[1]!.click()
    await app.settle()

    expect(saved).toEqual([{ mode: 'open' }])
    await vi.waitFor(() => expect(document.body.textContent).toContain('Sign-ups are open.'))
  })

  it('puts the choice back and shows the error when saving fails', async () => {
    const app = await open({ 'PUT /api/admin/sign-ups': () => makeProblemResponse(500, 'server-error', 'Something went wrong.') })

    findAllRadios(app)[0]!.click()
    await app.settle()

    expect(findAllRadios(app).map((r) => r.getAttribute('aria-checked'))).toEqual(['false', 'true'])
    await vi.waitFor(() => expect(readToasts()).toHaveLength(1))
    expect(document.body.textContent).not.toContain('Sign-ups are invite only.')
  })

  it('tells of a refusal that arrives after the page was left', async () => {
    let release = () => {}
    const passed = new Promise<void>((resolve) => (release = resolve))
    const app = await open({ 'PUT /api/admin/sign-ups': async () => (await passed, makeProblemResponse(500, 'server-error', 'Not changed.')) })
    findAllRadios(app)[0]!.click()
    await app.settle()
    await app.router.push('/admin/limits')

    release()

    await vi.waitFor(() => expect(readToasts()).toEqual(['Not changed.']))
  })

  it('says so when the setting cannot be loaded', async () => {
    const app = await open({ 'GET /api/admin/sign-ups': () => makeProblemResponse(500, 'server-error', 'Something went wrong.') })

    expect(app.root.textContent).toContain('Could not load the sign-up setting.')
    expect(findAllRadios(app)).toHaveLength(0)
  })
})
