import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { findAsk, findPanel, openPanel } from '@/test/accountPage'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { clickElement, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const benId = '7d6b0b1e-0000-4000-8000-000000000002'

type Answer = (request: Request) => Response | Promise<Response>
type Role = 'Owner' | 'Member'

let current: typeof household
let browser: ReturnType<typeof stubPasskeyBrowser>
let mounted: { unmount: () => void; stop: () => void } | null = null

const makeWithRoles = (mine: Role, bens: Role) => ({
  ...household,
  name: 'Coles',
  role: mine,
  members: [
    { accountId: cook.id, displayName: 'Ana', role: mine },
    { accountId: benId, displayName: 'Ben', role: bens },
  ],
})

async function open(mine: Role, bens: Role, extra: Record<string, Answer> = {}) {
  current = makeWithRoles(mine, bens)
  const answers: Record<string, Answer> = {
    'GET /api/auth/me': () => Response.json({ ...cook, displayName: 'Ana' }),
    'GET /api/auth/providers': () => Response.json({ google: false }),
    'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
    'GET /api/households': () => Response.json([current]),
    [`GET ${base}/eaters`]: () => Response.json([]),
    [`PUT ${base}/owners/${benId}`]: () => {
      current = makeWithRoles(current.role as Role, 'Owner')
      return Response.json(current)
    },
    [`DELETE ${base}/owners/me`]: () => {
      current = makeWithRoles('Member', 'Owner')
      return Response.json(current)
    },
    ...extra,
  }
  const app = await mountRoutedApp('/account', answers, true)
  mounted = app
  await openPanel(app, 'household')
  await vi.waitFor(() => expect(findPanel()!.querySelector('[data-household-member]')).not.toBeNull())
  return app
}

const section = () => findPanel()!.querySelector<HTMLElement>('[data-household]')!
const row = (id: string) => section().querySelector(`[data-household-member="${id}"]`)
const inDialog = (selector: string) => findAsk()?.querySelector(selector)

beforeEach(() => {
  localStorage.clear()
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

describe('the household members and their roles, on the account page', () => {
  it('lists every member with their role and marks the signed-in one', async () => {
    await open('Owner', 'Member')

    expect(readText(row(cook.id))).toContain('Ana (you)')
    expect(readText(row(cook.id))).toContain('Owner')
    expect(readText(row(benId))).toContain('Ben')
    expect(readText(row(benId))).not.toContain('(you)')
    expect(readText(row(benId))).toContain('Member')
  })

  it('offers an owner Make owner on a member and Step down on their own row, only once another owner exists', async () => {
    await open('Owner', 'Member')

    expect(row(benId)!.querySelector('[data-household-make-owner]')).not.toBeNull()
    expect(row(cook.id)!.querySelector('[data-household-step-down]')).toBeNull()
  })

  it('offers an owner no button to take another owner’s ownership away', async () => {
    await open('Owner', 'Owner')

    expect(row(benId)!.querySelector('button')).toBeNull()
    expect(row(cook.id)!.querySelector('[data-household-step-down]')).not.toBeNull()
  })

  it('shows a member the roles and no role buttons', async () => {
    await open('Member', 'Owner')

    expect(readText(row(benId))).toContain('Owner')
    expect(section().querySelector('[data-household-make-owner], [data-household-step-down]')).toBeNull()
  })

  it('asks first, then makes the member an owner and shows it', async () => {
    await open('Owner', 'Member')

    clickElement(row(benId)!.querySelector('[data-household-make-owner]'))
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())
    expect(readText(findAsk())).toContain('Make Ben an owner?')
    expect(readText(findAsk())).toContain('Owners can rename the household and invite people.')
    expect(current.members[1]!.role).toBe('Member')
    clickElement(inDialog('[data-household-make-owner-yes]'))

    await vi.waitFor(() => expect(readText(row(benId))).toContain('Owner'))
    expect(section().querySelector('[data-household-members-announcement]')?.textContent).toBe('Ben is now an owner.')
  })

  it('asks first, then steps down and shows the caller as a member with no buttons', async () => {
    await open('Owner', 'Owner')

    clickElement(row(cook.id)!.querySelector('[data-household-step-down]'))
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())
    expect(readText(findAsk())).toContain('Step down as owner?')
    expect(readText(findAsk())).toContain('You stay a member. Only an owner can make you an owner again.')
    clickElement(inDialog('[data-household-step-down-yes]'))

    await vi.waitFor(() => expect(readText(row(cook.id))).toContain('Member'))
    expect(section().querySelector('[data-household-make-owner], [data-household-step-down]')).toBeNull()
  })

  it('shows what the server refused and reloads the household', async () => {
    await open('Owner', 'Owner', {
      [`DELETE ${base}/owners/me`]: () => {
        current = makeWithRoles('Owner', 'Member')
        return makeProblemResponse(409, 'last-owner', 'A household needs an owner. Make another member an owner first.')
      },
    })

    clickElement(row(cook.id)!.querySelector('[data-household-step-down]'))
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())
    clickElement(inDialog('[data-household-step-down-yes]'))

    await expectToast('Could not change who is an owner')
    await expectToast('A household needs an owner.')
    await vi.waitFor(() => expect(section().querySelector('[data-household-step-down]')).toBeNull())
  })

  it('disables both buttons offline', async () => {
    await open('Owner', 'Member')
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() =>
      expect(row(benId)!.querySelector<HTMLButtonElement>('[data-household-make-owner]')!.disabled).toBe(true),
    )
  })
})

describe('a role question left open when the connection drops', () => {
  it.each([
    ['[data-household-make-owner]', benId, 'Member'],
    ['[data-household-step-down]', cook.id, 'Owner'],
  ] as const)('turns off the yes of %s', async (selector, pressed, bens) => {
    await open('Owner', bens)
    clickElement(row(pressed)!.querySelector(selector))
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())

    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() => expect(inDialog(`${selector.slice(0, -1)}-yes]`)).toHaveProperty('disabled', true))
  })
})

describe('changing roles beside a rename, and focus after it', () => {
  async function confirm(selector: string, id: string) {
    clickElement(row(id)!.querySelector(selector))
    await vi.waitFor(() => expect(findAsk()).not.toBeNull())
    clickElement(inDialog(`${selector.slice(0, -1)}-yes]`))
  }

  it.each([
    ['[data-household-make-owner]', benId, 'Member', `PUT ${base}/owners/${benId}`, benId, 'Owner'],
    ['[data-household-step-down]', cook.id, 'Owner', `DELETE ${base}/owners/me`, cook.id, 'Member'],
  ] as const)('sends %s after the rename before it, so that the older answer cannot undo it', async (selector, pressed, bens, route, changed, role) => {
    let answerRename = () => {}
    const app = await open('Owner', bens, {
      [`PUT ${base}`]: async (request) => {
        const name = String((await request.json()).name)
        current = { ...current, name }
        const before = Response.json(current)
        return new Promise<Response>((resolve) => (answerRename = () => resolve(before)))
      },
    })
    const field = section().querySelector<HTMLInputElement>('[data-household-name-input]')!
    field.focus()
    app.type(field, 'Oak Street')
    field.blur()
    await app.settle()

    await confirm(selector, pressed)
    await app.settle()
    expect(app.requests.some((r) => `${r.method} ${new URL(r.url).pathname}` === route)).toBe(false)
    answerRename()

    await vi.waitFor(() => expect(readText(row(changed)!.querySelector('[data-household-member-role]'))).toBe(role))
  })

  it.each([
    ['[data-household-make-owner]', benId, 'Member'],
    ['[data-household-step-down]', cook.id, 'Owner'],
  ] as const)('puts focus on Done once %s is confirmed and no button is left', async (selector, pressed, bens) => {
    await open('Owner', bens)

    await confirm(selector, pressed)

    await vi.waitFor(() => expect(findAsk()).toBeNull())
    await vi.waitFor(() => expect(document.activeElement?.hasAttribute('data-panel-done')).toBe(true))
  })
})
