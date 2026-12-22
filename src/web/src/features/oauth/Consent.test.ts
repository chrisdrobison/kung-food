import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household } from '@/test/recipeFakes'
import { readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

const leave = vi.hoisted(() => vi.fn())
vi.mock('./consentSource', async (original) => ({ ...(await original<typeof import('./consentSource')>()), continueAuthorization: leave }))

const query = 'response_type=code&client_id=https%3A%2F%2Fclaude.ai%2Foauth%2Fclient.json&redirect_uri=https%3A%2F%2Fclaude.ai%2Fcb&scope=plan%3Awrite&state=s1'
const other = { id: '11111111-0000-4000-8000-000000000002', name: 'Lake house' }

const makeDetails = (extra: object = {}) => ({
  clientHost: 'claude.ai',
  clientName: 'Claude',
  redirectHost: 'claude.ai',
  onlyLoopbackRedirects: false,
  requested: ['ChangeWeekPlan'],
  households: [{ id: household.id, name: household.name }],
  ...extra,
})

const mounted: { unmount(): void; stop(): void }[] = []
let answered: { query: string; allow: boolean; householdId?: string; permissions?: string[] }[]

const track = <T extends { unmount(): void; stop(): void }>(app: T) => (mounted.push(app), app)

async function open(consent: object = makeDetails(), extra: Record<string, (request: Request) => Response | Promise<Response>> = {}) {
  return track(await mountRoutedApp(`/consent?${query}`, {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/auth/providers': () => Response.json({ google: false }),
    'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
    'GET /api/oauth/consent': () => Response.json(consent),
    'POST /api/oauth/consent': async (request) => {
      answered.push(await request.json())
      return new Response(null, { status: 204 })
    },
    ...extra,
  }))
}

const page = (app: Awaited<ReturnType<typeof open>>) => app.root.querySelector('[data-consent]')!
const text = (app: Awaited<ReturnType<typeof open>>, hook: string) => app.root.querySelector(`[${hook}]`)?.textContent?.trim()

describe('the consent page', () => {
  beforeEach(() => {
    answered = []
    leave.mockReset()
    stubViewport(390)
  })
  afterEach(() => {
    mounted.splice(0).forEach((app) => (app.stop(), app.unmount()))
    vi.unstubAllGlobals()
  })

  it('says who asks by the host of its address, what it calls itself, and where the answer goes', async () => {
    const app = await open()
    await vi.waitFor(() => expect(page(app).getAttribute('data-state')).toBe('ready'))

    expect(text(app, 'data-consent-who')).toBe('claude.ai wants to connect')
    expect(text(app, 'data-consent-name')).toContain('Claude')
    expect(text(app, 'data-consent-redirect')).toContain('claude.ai')
    expect(app.root.querySelector('[data-consent-loopback]')).toBeNull()
  })

  it('warns when the answer goes only to this device', async () => {
    const app = await open(makeDetails({ onlyLoopbackRedirects: true, redirectHost: 'localhost' }))
    await vi.waitFor(() => expect(page(app).getAttribute('data-state')).toBe('ready'))

    expect(text(app, 'data-consent-loopback')).toContain('this device only')
  })

  it('ticks what the app asked for, and sends the choice with the household when allowed', async () => {
    const app = await open()
    await vi.waitFor(() => expect(page(app).getAttribute('data-state')).toBe('ready'))
    const findBox = (which: string) =>
      app.root.querySelector(`[data-mcp-permission-${which}]`)!.closest('[data-slot="item"]')!.querySelector<HTMLElement>('[role="checkbox"]')!
    expect(findBox('plan').getAttribute('aria-checked')).toBe('true')
    expect(findBox('recipes').getAttribute('aria-checked')).toBe('false')

    app.button('Allow').click()
    await vi.waitFor(() => expect(leave).toHaveBeenCalledWith(query))

    expect(answered).toEqual([{ query, allow: true, householdId: household.id, permissions: ['ChangeWeekPlan'] }])
  })

  it('offers a choice of household only when there is more than one', async () => {
    const one = await open()
    await vi.waitFor(() => expect(page(one).getAttribute('data-state')).toBe('ready'))
    expect(one.root.querySelector('[data-consent-household]')).toBeNull()

    const two = await open(makeDetails({ households: [{ id: household.id, name: household.name }, other] }))
    await vi.waitFor(() => expect(page(two).getAttribute('data-state')).toBe('ready'))
    const select = two.root.querySelector<HTMLSelectElement>('[data-consent-household] select')!
    select.value = other.id
    select.dispatchEvent(new Event('change'))
    two.button('Allow').click()
    await vi.waitFor(() => expect(answered).toHaveLength(1))

    expect(answered[0]!.householdId).toBe(other.id)
  })

  it('sends a denial with no household and no permissions', async () => {
    const app = await open()
    await vi.waitFor(() => expect(page(app).getAttribute('data-state')).toBe('ready'))

    app.button('Deny').click()
    await vi.waitFor(() => expect(leave).toHaveBeenCalled())

    expect(answered).toEqual([{ query, allow: false }])
  })

  it('shows the refusal and no way to allow when the app cannot be connected', async () => {
    const app = await open(makeDetails(), { 'GET /api/oauth/consent': () => makeProblemResponse(400, 'oauth-client-not-accepted', 'This app cannot be connected. It may be gone.') })
    await vi.waitFor(() => expect(page(app).getAttribute('data-state')).toBe('refused'))

    expect(text(app, 'data-consent-refused')).toContain('cannot be connected')
    expect(app.button('Allow')).toBeUndefined()
  })

  it('stays on the page with the problem when the answer is refused', async () => {
    const app = await open(makeDetails(), { 'POST /api/oauth/consent': () => makeProblemResponse(404, 'no-such-household', 'There is no such household.') })
    await vi.waitFor(() => expect(page(app).getAttribute('data-state')).toBe('ready'))

    app.button('Allow').click()
    await vi.waitFor(() => expect(readToasts()).toHaveLength(1))

    expect(leave).not.toHaveBeenCalled()
  })

  it('asks a member who is not signed in to sign in, and comes back to the same request', async () => {
    const app = track(await mountRoutedApp(`/consent?${query}`, { 'GET /api/auth/providers': () => Response.json({ google: false }) }))

    expect(app.router.currentRoute.value.name).toBe('sign-in')
    expect(app.router.currentRoute.value.query.redirect).toBe(`/consent?${query}`)
  })
})
