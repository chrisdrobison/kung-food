import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { closePanel, findAsk, findPanel, openPanel } from '@/test/accountPage'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const benId = '7d6b0b1e-0000-4000-8000-000000000002'
const token = 'dG9rZW50b2tlbnRva2VudG9rZW50b2tlbnRva2VudG9rZW4'
const first = { id: 'i1', createdBy: cook.id, createdAt: '2026-12-12T10:00:00Z', expiresAt: '2026-12-19T10:00:00Z' }
const second = { id: 'i2', createdBy: benId, createdAt: '2026-12-14T10:00:00Z', expiresAt: '2026-12-21T10:00:00Z' }
const strangers = { id: 'i3', createdBy: '7d6b0b1e-0000-4000-8000-0000000000ff', createdAt: '2026-12-15T10:00:00Z', expiresAt: '2026-12-22T10:00:00Z' }

type Answer = (request: Request) => Response | Promise<Response>
type Role = 'Owner' | 'Member'

let open: (typeof first)[]
let browser: ReturnType<typeof stubPasskeyBrowser>
let mounted: { unmount: () => void; stop: () => void } | null = null

const makeWithRole = (mine: Role) => ({
  ...household,
  name: 'Maple Street',
  role: mine,
  members: [
    { accountId: cook.id, displayName: 'Ana', role: mine },
    { accountId: benId, displayName: 'Ben', role: 'Owner' },
  ],
})

async function mount(mine: Role, extra: Record<string, Answer> = {}) {
  const answers: Record<string, Answer> = {
    'GET /api/auth/me': () => Response.json({ ...cook, displayName: 'Ana' }),
    'GET /api/auth/providers': () => Response.json({ google: false }),
    'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
    'GET /api/households': () => Response.json([makeWithRole(mine)]),
    [`GET ${base}/eaters`]: () => Response.json([]),
    [`GET ${base}/invitations`]: () => Response.json(open),
    [`POST ${base}/invitations`]: () => {
      open = [...open, { id: 'i4', createdBy: cook.id, createdAt: '2026-12-19T10:00:00Z', expiresAt: '2026-12-26T10:00:00Z' }]
      return Response.json({ id: 'i4', token, expiresAt: '2026-12-26T10:00:00Z' }, { status: 201 })
    },
    [`DELETE ${base}/invitations/i1`]: () => {
      open = open.filter((i) => i.id !== 'i1')
      return new Response(null, { status: 204 })
    },
    ...extra,
  }
  const app = await mountRoutedApp('/account', answers, true)
  mounted = app
  await openPanel(app, 'household')
  await vi.waitFor(() => expect(findPanel()!.querySelector('[data-household-member]')).not.toBeNull())
  return app
}

const invitations = () => findPanel()!.querySelector<HTMLElement>('[data-invitations]')
const findAllRows = () => [...findPanel()!.querySelectorAll('[data-invitation] > span')].map(readText)
const invite = () => findPanel()!.querySelector<HTMLButtonElement>('[data-invitation-make]')!

beforeEach(() => {
  localStorage.clear()
  open = [first, second, strangers]
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  mounted?.stop()
  mounted?.unmount()
  mounted = null
  vi.unstubAllGlobals()
  browser.restore()
})

describe('invitation links, on the account page', () => {
  it('lists the open invitations oldest first, each with who made it and the day it stops working', async () => {
    await mount('Owner')
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(3))

    expect(findAllRows()).toEqual([
      'Link from Ana, works until 19 December',
      'Link from Ben, works until 21 December',
      'Link, works until 22 December',
    ])
  })

  it('makes a link on request and shows it once, with how long it works, and adds it to the list', async () => {
    await mount('Owner')
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(3))

    invite().click()

    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-invitation-link]')).not.toBeNull())
    const field = findPanel()!.querySelector<HTMLInputElement>('[data-invitation-link]')!
    expect(field.value).toBe(`${window.location.origin}/households/join#${token}`)
    expect(field.readOnly).toBe(true)
    expect(readText(invitations())).toContain('It works once, for 7 days. You will not see it again.')
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(4))
    expect(findAllRows()[3]).toBe('Link from Ana, works until 26 December')
  })

  it('keeps the link made while the panel is closed and opened again', async () => {
    const app = await mount('Owner')
    invite().click()
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-invitation-link]')).not.toBeNull())

    await closePanel()
    await openPanel(app, 'household')

    expect(findPanel()!.querySelector<HTMLInputElement>('[data-invitation-link]')!.value).toBe(`${window.location.origin}/households/join#${token}`)
  })

  it('copies the link to the clipboard', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { writeText } })
    await mount('Owner')

    invite().click()
    await vi.waitFor(() => expect(findPanel()!.querySelector('[data-invitation-link]')).not.toBeNull())
    findPanel()!.querySelector<HTMLButtonElement>('[data-invitation-copy]')!.click()

    await vi.waitFor(() => expect(writeText).toHaveBeenCalledWith(`${window.location.origin}/households/join#${token}`))
  })

  it('withdraws a link at once, without asking, and takes its row away', async () => {
    await mount('Owner')
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(3))
    const withdraw = findPanel()!.querySelector<HTMLButtonElement>('[data-invitation] button')!
    expect(withdraw.getAttribute('aria-label')).toBe('Withdraw this link')

    withdraw.click()

    await vi.waitFor(() => expect(findAllRows()).toHaveLength(2))
    expect(findAllRows()[0]).toContain('Link from Ben')
    expect(findAsk()).toBeNull()
  })

  it('shows what the server refused', async () => {
    await mount('Owner', { [`POST ${base}/invitations`]: () => makeProblemResponse(403, 'not-an-owner', 'Only an owner can invite people.') })
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(3))

    invite().click()

    await expectToast('Only an owner can invite people.')
    expect(findPanel()!.querySelector('[data-invitation-link]')).toBeNull()
  })

  it('shows a member who is not an owner no button and no list, and asks the server for none', async () => {
    const app = await mount('Member')

    expect(invitations()).toBeNull()
    expect(findPanel()!.querySelector('[data-invitation-make]')).toBeNull()
    expect(app.requests.some((r) => new URL(r.url).pathname.endsWith('/invitations'))).toBe(false)
  })

  it('disables making and withdrawing while offline, under the household’s needs-a-connection line', async () => {
    await mount('Owner')
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(3))

    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(invite().disabled).toBe(true))
    expect(findPanel()!.querySelector<HTMLButtonElement>('[data-invitation] button')!.disabled).toBe(true)
    expect(readText(findPanel()!.querySelector('[data-household-offline]'))).toBe('Changing the household needs a connection.')
  })
})
