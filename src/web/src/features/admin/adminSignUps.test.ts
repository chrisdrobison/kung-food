import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, problem } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { clearToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { actionText } from './adminActivityText'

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

const radios = (app: Awaited<ReturnType<typeof open>>) => [...app.root.querySelectorAll<HTMLElement>('[role="radio"]')]
const text = (el: Element | null | undefined) => el?.textContent?.replace(/\s+/g, ' ').trim()

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  mode = 'open'
  saved = []
  clearToasts()
})
afterEach(() => apps.splice(0).forEach((app) => app.unmount()))

describe('the Sign-ups page', () => {
  it('has the heading, the group and each option with its sentence, the current mode chosen', async () => {
    mode = 'inviteOnly'
    const app = await open()

    expect(app.root.querySelector('h1')?.textContent).toBe('Sign-ups')
    expect(text(app.root)).toContain('Who can create an account')
    expect(app.root.querySelector('[role="radiogroup"]')?.getAttribute('aria-label')).toBe('Who can create an account')
    const labels = radios(app).map((r) => text(r.closest('label')))
    expect(labels[0]).toMatch(/^Anyone\s*Anyone who opens this server can create an account\.$/)
    expect(labels[1]).toMatch(/^Invite only\s*Only people with an invitation can create an account\.$/)
    expect(radios(app).map((r) => r.getAttribute('aria-checked'))).toEqual(['false', 'true'])
  })

  it('explains in an info popover that household invitations still work', async () => {
    const app = await open()

    app.root.querySelector<HTMLButtonElement>('[data-info]')!.click()
    await vi.waitFor(() =>
      expect(text(document.body.querySelector('[data-info-content]'))).toBe(
        'Household invitations still work when sign-ups are invite only. Owners can add their own people.',
      ),
    )
  })

  it('saves at once when Invite only is chosen and says so in a toast', async () => {
    const app = await open()

    radios(app)[1]!.click()
    await app.settle()

    expect(saved).toEqual([{ mode: 'inviteOnly' }])
    expect(radios(app).map((r) => r.getAttribute('aria-checked'))).toEqual(['false', 'true'])
    await vi.waitFor(() => expect(document.body.textContent).toContain('Sign-ups are invite only.'))
  })

  it('saves at once when Anyone is chosen and says so in a toast', async () => {
    mode = 'inviteOnly'
    const app = await open()

    radios(app)[0]!.click()
    await app.settle()

    expect(saved).toEqual([{ mode: 'open' }])
    await vi.waitFor(() => expect(document.body.textContent).toContain('Sign-ups are open.'))
  })

  it('puts the choice back and shows the error when saving fails', async () => {
    const app = await open({ 'PUT /api/admin/sign-ups': () => problem(500, 'server-error', 'Something went wrong.') })

    radios(app)[1]!.click()
    await app.settle()

    expect(radios(app).map((r) => r.getAttribute('aria-checked'))).toEqual(['true', 'false'])
    expect(app.root.querySelector('[role="alert"]')).not.toBeNull()
    expect(document.body.textContent).not.toContain('Sign-ups are invite only.')
  })

  it('says so when the setting cannot be loaded', async () => {
    const app = await open({ 'GET /api/admin/sign-ups': () => problem(500, 'server-error', 'Something went wrong.') })

    expect(app.root.textContent).toContain('Could not load the sign-up setting.')
    expect(radios(app)).toHaveLength(0)
  })
})

describe('the Activity words for sign-ups', () => {
  it('reads each action as a sentence', () => {
    expect(actionText('sign-ups-closed')).toBe('Made sign-ups invite only')
    expect(actionText('sign-ups-opened')).toBe('Opened sign-ups')
    expect(actionText('sign-up-invite-made')).toBe('Made a sign-up invite')
    expect(actionText('sign-up-invite-revoked')).toBe('Revoked a sign-up invite')
  })
})
