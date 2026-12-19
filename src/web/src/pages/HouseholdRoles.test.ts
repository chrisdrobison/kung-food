import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, problem, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const benId = '7d6b0b1e-0000-4000-8000-000000000002'

type Answer = (request: Request) => Response | Promise<Response>
type Role = 'Owner' | 'Member'

let current: typeof household
let browser: ReturnType<typeof stubPasskeyBrowser>

const withRoles = (mine: Role, bens: Role) => ({
  ...household,
  name: 'Coles',
  role: mine,
  members: [
    { accountId: cook.id, displayName: 'Ana', role: mine },
    { accountId: benId, displayName: 'Ben', role: bens },
  ],
})

async function open(mine: Role, bens: Role, extra: Record<string, Answer> = {}) {
  current = withRoles(mine, bens)
  const answers: Record<string, Answer> = {
    'GET /api/auth/me': () => Response.json({ ...cook, displayName: 'Ana' }),
    'GET /api/auth/providers': () => Response.json({ google: false }),
    'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
    'GET /api/households': () => Response.json([current]),
    [`GET ${base}/eaters`]: () => Response.json([]),
    [`PUT ${base}/owners/${benId}`]: () => {
      current = withRoles(current.role as Role, 'Owner')
      return Response.json(current)
    },
    [`DELETE ${base}/owners/me`]: () => {
      current = withRoles('Member', 'Owner')
      return Response.json(current)
    },
    ...extra,
  }
  const app = await mountRoutedApp('/account', answers, true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-household-member]')).not.toBeNull())
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const section = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-household]')!
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const click = (element: Element | null | undefined) => (element as HTMLElement).click()
const row = (app: Mounted, id: string) => section(app).querySelector(`[data-household-member="${id}"]`)
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const inDialog = (selector: string) => dialog()?.querySelector(selector)

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  vi.unstubAllGlobals()
  browser.restore()
})

describe('the household members and their roles, on the account page', () => {
  it('lists every member with their role and marks the signed-in one', async () => {
    const app = await open('Owner', 'Member')

    expect(text(row(app, cook.id))).toContain('Ana (you)')
    expect(text(row(app, cook.id))).toContain('Owner')
    expect(text(row(app, benId))).toContain('Ben')
    expect(text(row(app, benId))).not.toContain('(you)')
    expect(text(row(app, benId))).toContain('Member')
    app.stop()
  })

  it('offers an owner Make owner on a member and Step down on their own row, only once another owner exists', async () => {
    const app = await open('Owner', 'Member')

    expect(row(app, benId)!.querySelector('[data-household-make-owner]')).not.toBeNull()
    expect(row(app, cook.id)!.querySelector('[data-household-step-down]')).toBeNull()
    app.stop()
  })

  it('offers an owner no button to take another owner’s ownership away', async () => {
    const app = await open('Owner', 'Owner')

    expect(row(app, benId)!.querySelector('button')).toBeNull()
    expect(row(app, cook.id)!.querySelector('[data-household-step-down]')).not.toBeNull()
    app.stop()
  })

  it('shows a member the roles and no role buttons', async () => {
    const app = await open('Member', 'Owner')

    expect(text(row(app, benId))).toContain('Owner')
    expect(section(app).querySelector('[data-household-make-owner], [data-household-step-down]')).toBeNull()
    app.stop()
  })

  it('asks first, then makes the member an owner and shows it', async () => {
    const app = await open('Owner', 'Member')

    click(row(app, benId)!.querySelector('[data-household-make-owner]'))
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    expect(text(dialog())).toContain('Make Ben an owner?')
    expect(text(dialog())).toContain('Owners can rename the household and invite people.')
    expect(current.members[1]!.role).toBe('Member')
    click(inDialog('[data-household-make-owner-yes]'))

    await vi.waitFor(() => expect(text(row(app, benId))).toContain('Owner'))
    expect(section(app).querySelector('[data-household-members-announcement]')?.textContent).toBe('Ben is now an owner.')
    app.stop()
  })

  it('asks first, then steps down and shows the caller as a member with no buttons', async () => {
    const app = await open('Owner', 'Owner')

    click(row(app, cook.id)!.querySelector('[data-household-step-down]'))
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    expect(text(dialog())).toContain('Step down as owner?')
    expect(text(dialog())).toContain('You stay a member. Only an owner can make you an owner again.')
    click(inDialog('[data-household-step-down-yes]'))

    await vi.waitFor(() => expect(text(row(app, cook.id))).toContain('Member'))
    expect(section(app).querySelector('[data-household-make-owner], [data-household-step-down]')).toBeNull()
    app.stop()
  })

  it('shows what the server refused and reloads the household', async () => {
    const app = await open('Owner', 'Owner', {
      [`DELETE ${base}/owners/me`]: () => {
        current = withRoles('Owner', 'Member')
        return problem(409, 'last-owner', 'A household needs an owner. Make another member an owner first.')
      },
    })

    click(row(app, cook.id)!.querySelector('[data-household-step-down]'))
    await vi.waitFor(() => expect(dialog()).not.toBeNull())
    click(inDialog('[data-household-step-down-yes]'))

    await vi.waitFor(() => expect(section(app).querySelector('[data-household-members-problem]')).not.toBeNull())
    expect(text(section(app).querySelector('[data-household-members-problem]'))).toContain('Could not change who is an owner')
    expect(text(section(app).querySelector('[data-household-members-problem]'))).toContain('A household needs an owner.')
    await vi.waitFor(() => expect(section(app).querySelector('[data-household-step-down]')).toBeNull())
    app.stop()
  })

  it('disables both buttons offline', async () => {
    const app = await open('Owner', 'Member')
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))

    await vi.waitFor(() =>
      expect(row(app, benId)!.querySelector<HTMLButtonElement>('[data-household-make-owner]')!.disabled).toBe(true),
    )
    app.stop()
  })
})
