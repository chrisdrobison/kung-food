import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AdminHousehold, AdminHouseholdList } from '@/api'
import { cook, problem, stubPasskeyBrowser } from '@/test/authFakes'
import { chooseFromMenu, menuButton, menuEntriesOf } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { stubViewport } from '@/test/viewport'
import { actionText } from './adminActivityText'

let browser: ReturnType<typeof stubPasskeyBrowser>
const apps: { unmount(): void }[] = []

const alder: AdminHousehold = {
  id: 'a0000000-0000-4000-8000-000000000001',
  name: 'Alder',
  ownerEmails: ['ana@example.com', 'ben@example.com'],
  memberCount: 2,
  eaterCount: 3,
  recipeCount: 41,
  recipePhotoCount: 12,
  spentUsd: 0.42,
  budgetUsd: 1,
  hasOwnBudget: false,
  createdAt: '2026-03-03T12:00:00Z',
  suspended: false,
}
const birch: AdminHousehold = {
  id: 'a0000000-0000-4000-8000-000000000002',
  name: 'Birch',
  ownerEmails: ['cy@example.com'],
  memberCount: 1,
  eaterCount: 1,
  recipeCount: 1,
  recipePhotoCount: 0,
  spentUsd: 3,
  budgetUsd: 3,
  hasOwnBudget: true,
  createdAt: null,
  suspended: true,
}
const page = (households: AdminHousehold[], total = households.length): AdminHouseholdList => ({ households, total, page: 1, pageSize: 50 })

const admin = { ...cook, displayName: 'Ana', isInstanceAdmin: true }
type Extra = Record<string, (request: Request) => Response | Promise<Response>>

async function open(path = '/admin/households', households: () => AdminHousehold[] = () => [alder, birch], extra: Extra = {}) {
  const app = await mountRoutedApp(
    path,
    {
      'GET /api/auth/me': () => Response.json(admin),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
      'GET /api/admin/overview': () => Response.json({ instanceAdmins: 1 }),
      'GET /api/admin/households': () => Response.json(page(households())),
      ...extra,
    },
    true,
  )
  apps.push(app)
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const text = (el: Element | null | undefined) => el?.textContent?.replace(/\s+/g, ' ').trim()
const rows = (app: Mounted) => [...app.root.querySelectorAll('[data-household]')]
const asked = (app: Mounted) => app.requests.filter((r) => new URL(r.url).pathname === '/api/admin/households').map((r) => new URL(r.url).searchParams.toString())
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const dialogText = () => text(dialog())
const press = (label: string) => [...dialog()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === label)!.click()
const field = () => dialog()!.querySelector<HTMLInputElement>('input')!
const menuFor = (app: Mounted, name: string) => menuButton(app.root, `Actions for ${name}`)!

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})
afterEach(() => {
  apps.splice(0).forEach((app) => app.unmount())
  browser.restore()
  vi.unstubAllGlobals()
})

describe('the Households page', () => {
  it('shows each household with its owners, its size, its spend with the Own budget chip, and when it was made', async () => {
    const app = await open()

    expect(app.root.querySelector('h1')?.textContent).toBe('Households')
    expect(text(app.root)).toContain('2 households')
    const [first, second] = rows(app)
    expect(text(first!.querySelector('strong'))).toBe('Alder')
    expect(text(first)).toContain('Owners: ana@example.com, ben@example.com')
    expect(text(first)).toContain('2 members · 3 eaters · 41 recipes · 12 photos')
    expect(text(first)).toContain('$0.42 of $1.00 this month')
    expect(text(first)).not.toContain('Own budget')
    expect(text(first)).toContain('Created 3 March 2026')
    expect(text(second)).toContain('1 member · 1 eater · 1 recipe · 0 photos')
    expect(text(second)).toContain('$3.00 of $3.00 this month')
    expect(text(second)).toContain('Own budget')
    expect(text(second)).toContain('Created: unknown')
  })

  it('offers Set budget on a row’s menu', async () => {
    const app = await open()

    expect((await menuEntriesOf(menuFor(app, 'Alder'))).map((e) => e.textContent?.trim())).toEqual(['Set budget', 'Suspend'])
  })

  it('badges a suspended household and offers Resume in place of Suspend', async () => {
    const app = await open()
    const [first, second] = rows(app)

    expect(text(first)).not.toContain('Suspended')
    expect(text(second)).toContain('Suspended')
    expect((await menuEntriesOf(menuFor(app, 'Birch'))).map((e) => e.textContent?.trim())).toEqual(['Set budget', 'Resume'])
  })

  it('searches by what is typed and keeps it, with the sort, in the address', async () => {
    const app = await open('/admin/households?sort=spend&page=2')

    app.type(app.input('Search by name or email'), ' birch ')
    app.input('Search by name or email').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))
    await app.settle()

    expect(app.where().query).toEqual({ search: 'birch', sort: 'spend' })
    expect(asked(app).at(-1)).toBe('search=birch&sort=spend&page=1')
  })

  it('sorts by Newest or Highest spend and keeps the choice in the address', async () => {
    const app = await open('/admin/households?search=a')
    const sort = app.root.querySelector<HTMLSelectElement>('select')!
    expect([...sort.options].map((o) => o.textContent)).toEqual(['Newest', 'Highest spend'])

    sort.value = 'spend'
    sort.dispatchEvent(new Event('change', { bubbles: true }))
    await app.settle()

    expect(app.where().query).toEqual({ search: 'a', sort: 'spend' })
    expect(asked(app).at(-1)).toBe('search=a&sort=spend&page=1')
  })

  it('shows what no household matches', async () => {
    const app = await open('/admin/households?search=zed', () => [])

    expect(app.root.textContent).toContain('No households match “zed”.')
  })

  it('says so when the list cannot be loaded', async () => {
    const app = await open('/admin/households', () => [], { 'GET /api/admin/households': () => problem(500, 'server-error', 'Something went wrong.') })

    expect(app.root.textContent).toContain('Could not load the households.')
  })
})

describe('setting a household’s budget', () => {
  it('opens with the budget it has and the one sentence, and offers no Use server default without its own budget', async () => {
    const app = await open()

    await chooseFromMenu(menuFor(app, 'Alder'), 'Set budget')

    expect(dialogText()).toContain('Budget for Alder')
    expect(dialogText()).toContain('$0 turns AI off for this household.')
    expect(field().value).toBe('1.00')
    expect([...dialog()!.querySelectorAll('button')].map((b) => b.textContent?.trim())).toEqual(['Cancel', 'Save'])
  })

  it('saves the amount typed and shows the list again', async () => {
    const puts: unknown[] = []
    let budget = alder
    const app = await open('/admin/households', () => [budget, birch], {
      [`PUT /api/admin/households/${alder.id}/budget`]: async (r) => {
        puts.push(await r.json())
        budget = { ...alder, budgetUsd: 2.5, hasOwnBudget: true }
        return new Response(null, { status: 204 })
      },
    })

    await chooseFromMenu(menuFor(app, 'Alder'), 'Set budget')
    app.type(field(), '2.5')
    press('Save')

    await vi.waitFor(() => expect(dialog()).toBeNull())
    expect(puts).toEqual([{ usd: 2.5 }])
    await vi.waitFor(() => expect(text(rows(app)[0])).toContain('$0.42 of $2.50 this month'))
    expect(text(rows(app)[0])).toContain('Own budget')
  })

  it('offers Use server default for a household with its own budget and clears it', async () => {
    const deletes: string[] = []
    const app = await open('/admin/households', () => [alder, birch], {
      [`DELETE /api/admin/households/${birch.id}/budget`]: (r) => (deletes.push(new URL(r.url).pathname), new Response(null, { status: 204 })),
    })

    await chooseFromMenu(menuFor(app, 'Birch'), 'Set budget')
    expect(field().value).toBe('3.00')
    press('Use server default')

    await vi.waitFor(() => expect(dialog()).toBeNull())
    expect(deletes).toEqual([`/api/admin/households/${birch.id}/budget`])
  })

  it('cannot save an empty field and sends nothing when cancelled', async () => {
    const app = await open()

    await chooseFromMenu(menuFor(app, 'Alder'), 'Set budget')
    app.type(field(), '')
    await app.settle()
    expect([...dialog()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Save')!.disabled).toBe(true)
    press('Cancel')

    await vi.waitFor(() => expect(dialog()).toBeNull())
    expect(app.requests.filter((r) => r.method !== 'GET')).toHaveLength(0)
  })

  it('shows the server’s refusal in the dialog and keeps it open', async () => {
    const app = await open('/admin/households', () => [alder, birch], {
      [`PUT /api/admin/households/${alder.id}/budget`]: () => problem(400, 'budget-invalid', 'A budget is from $0 to $10,000, in whole cents.'),
    })

    await chooseFromMenu(menuFor(app, 'Alder'), 'Set budget')
    app.type(field(), '1.005')
    press('Save')

    await vi.waitFor(() => expect(dialogText()).toContain('A budget is from $0 to $10,000, in whole cents.'))
  })
})

describe('suspending and resuming a household', () => {
  it('asks once, with the household’s name and nothing is deleted, and suspends on Suspend', async () => {
    const puts: string[] = []
    let suspended = false
    const app = await open('/admin/households', () => [{ ...alder, suspended }, birch], {
      [`PUT /api/admin/households/${alder.id}/suspended`]: (r) => ((suspended = true), puts.push(new URL(r.url).pathname), new Response(null, { status: 204 })),
    })

    await chooseFromMenu(menuFor(app, 'Alder'), 'Suspend')

    expect(dialogText()).toContain("Members can't open Alder until you resume it. Nothing is deleted.")
    expect([...dialog()!.querySelectorAll('button')].map((b) => b.textContent?.trim())).toEqual(['Cancel', 'Suspend'])
    expect(puts).toEqual([])
    press('Suspend')

    await vi.waitFor(() => expect(dialog()).toBeNull())
    expect(puts).toEqual([`/api/admin/households/${alder.id}/suspended`])
    await vi.waitFor(() => expect(text(rows(app)[0])).toContain('Suspended'))
  })

  it('sends nothing when cancelled', async () => {
    const app = await open()

    await chooseFromMenu(menuFor(app, 'Alder'), 'Suspend')
    press('Cancel')

    await vi.waitFor(() => expect(dialog()).toBeNull())
    expect(app.requests.filter((r) => r.method !== 'GET')).toHaveLength(0)
  })

  it('shows the server’s refusal in the dialog and keeps it open', async () => {
    const app = await open('/admin/households', () => [alder, birch], {
      [`PUT /api/admin/households/${alder.id}/suspended`]: () => problem(404, 'no-such-household', 'There is no household with that id.'),
    })

    await chooseFromMenu(menuFor(app, 'Alder'), 'Suspend')
    press('Suspend')

    await vi.waitFor(() => expect(dialogText()).toContain('There is no household with that id.'))
  })

  it('resumes at once, with nothing asked first', async () => {
    const deletes: string[] = []
    let suspended = true
    const app = await open('/admin/households', () => [alder, { ...birch, suspended }], {
      [`DELETE /api/admin/households/${birch.id}/suspended`]: (r) => ((suspended = false), deletes.push(new URL(r.url).pathname), new Response(null, { status: 204 })),
    })

    await chooseFromMenu(menuFor(app, 'Birch'), 'Resume')

    expect(dialog()).toBeNull()
    expect(deletes).toEqual([`/api/admin/households/${birch.id}/suspended`])
    await vi.waitFor(() => expect(text(rows(app)[1])).not.toContain('Suspended'))
  })

  it('reads in Activity as a sentence', () => {
    expect(actionText('household-suspended')).toBe('Suspended household')
    expect(actionText('household-resumed')).toBe('Resumed household')
  })
})

describe('the Activity words for budgets', () => {
  it('reads each action as a sentence', () => {
    expect(actionText('model-budget-default-set')).toBe('Set the model budget default')
    expect(actionText('household-budget-set')).toBe('Set a household budget')
    expect(actionText('household-budget-cleared')).toBe('Cleared a household budget')
  })
})
