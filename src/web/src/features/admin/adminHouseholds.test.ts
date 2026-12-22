import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AdminHousehold, AdminHouseholdList } from '@/api'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { chooseFromMenu, findMenuButton, readMenuEntries } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { describeAction } from './adminActivityText'
import { findDialog, readText } from '@/test/queries'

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
  deleting: false,
  storageUsedBytes: 222_298_112,
  storageQuotaBytes: 1_073_741_824,
  hasOwnStorageQuota: false,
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
  deleting: false,
  storageUsedBytes: 5_242_880,
  storageQuotaBytes: null,
  hasOwnStorageQuota: true,
}
const makePage = (households: AdminHousehold[], total = households.length): AdminHouseholdList => ({ households, total, page: 1, pageSize: 50 })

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
      'GET /api/admin/households': () => Response.json(makePage(households())),
      'POST /api/auth/sign-in/begin': () => Response.json({ challenge: 'BAUG' }),
      ...extra,
    },
    true,
  )
  apps.push(app)
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const findAllRows = (app: Mounted) => [...app.root.querySelectorAll('[data-household]')]
const asked = (app: Mounted) => app.requests.filter((r) => new URL(r.url).pathname === '/api/admin/households').map((r) => new URL(r.url).searchParams.toString())
const dialogText = () => readText(findDialog())
const press = (label: string) => [...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === label)!.click()
const field = () => findDialog()!.querySelector<HTMLInputElement>('input')!
const menuFor = (app: Mounted, name: string) => findMenuButton(app.root, `Actions for ${name}`)!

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
    expect(readText(app.root)).toContain('2 households')
    const [first, second] = findAllRows(app)
    expect(readText(first!.querySelector('strong'))).toBe('Alder')
    expect(readText(first)).toContain('Owners: ana@example.com, ben@example.com')
    expect(readText(first)).toContain('2 members · 3 eaters · 41 recipes · 12 photos')
    expect(readText(first)).toContain('$0.42 of $1.00 this month')
    expect(readText(first)).not.toContain('Own budget')
    expect(readText(first)).toContain('Created 3 March 2026')
    expect(readText(second)).toContain('1 member · 1 eater · 1 recipe · 0 photos')
    expect(readText(second)).toContain('$3.00 of $3.00 this month')
    expect(readText(second)).toContain('Own budget')
    expect(readText(second)).toContain('Created: unknown')
  })

  it('offers Set budget and Set storage quota on a row’s menu', async () => {
    const app = await open()

    expect((await readMenuEntries(menuFor(app, 'Alder'))).map((e) => e.textContent?.trim())).toEqual(['Set budget', 'Set storage quota', 'Suspend'])
  })

  it('badges a suspended household and offers Resume in place of Suspend', async () => {
    const app = await open()
    const [first, second] = findAllRows(app)

    expect(readText(first)).not.toContain('Suspended')
    expect(readText(second)).toContain('Suspended')
    expect((await readMenuEntries(menuFor(app, 'Birch'))).map((e) => e.textContent?.trim())).toEqual(['Set budget', 'Set storage quota', 'Resume', 'Delete'])
  })

  it('searches by what is typed and keeps it, with the sort, in the address', async () => {
    const app = await open('/admin/households?sort=spend&page=2')

    app.type(app.input('Search by name or email'), ' birch ')
    app.input('Search by name or email').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))
    await app.settle()

    expect(app.where().query).toEqual({ search: 'birch', sort: 'spend' })
    expect(asked(app).at(-1)).toBe('search=birch&sort=spend&page=1')
  })

  it('sorts by Newest, Highest spend or Most storage and keeps the choice in the address', async () => {
    const app = await open('/admin/households?search=a')
    const sort = app.root.querySelector<HTMLSelectElement>('select')!
    expect([...sort.options].map((o) => o.textContent)).toEqual(['Newest', 'Highest spend', 'Most storage'])

    sort.value = 'spend'
    sort.dispatchEvent(new Event('change', { bubbles: true }))
    await app.settle()

    expect(app.where().query).toEqual({ search: 'a', sort: 'spend' })
    expect(asked(app).at(-1)).toBe('search=a&sort=spend&page=1')

    sort.value = 'storage'
    sort.dispatchEvent(new Event('change', { bubbles: true }))
    await app.settle()

    expect(app.where().query).toEqual({ search: 'a', sort: 'storage' })
    expect(asked(app).at(-1)).toBe('search=a&sort=storage&page=1')
  })

  it('shows what each household stored against its quota, with the Own quota chip', async () => {
    const app = await open()
    const [first, second] = findAllRows(app)

    expect(readText(first!.querySelector('[data-household-storage]'))).toBe('212 MB of 1 GB stored')
    expect(readText(first)).not.toContain('Own quota')
    expect(readText(second!.querySelector('[data-household-storage]'))).toBe('5 MB stored, no limit')
    expect(readText(second)).toContain('Own quota')
  })

  it('shows what no household matches', async () => {
    const app = await open('/admin/households?search=zed', () => [])

    expect(app.root.textContent).toContain('No households match “zed”.')
  })

  it('says so when the list cannot be loaded', async () => {
    const app = await open('/admin/households', () => [], { 'GET /api/admin/households': () => makeProblemResponse(500, 'server-error', 'Something went wrong.') })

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
    expect([...findDialog()!.querySelectorAll('button')].map((b) => b.textContent?.trim())).toEqual(['Cancel', 'Save'])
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

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(puts).toEqual([{ usd: 2.5 }])
    await vi.waitFor(() => expect(readText(findAllRows(app)[0])).toContain('$0.42 of $2.50 this month'))
    expect(readText(findAllRows(app)[0])).toContain('Own budget')
  })

  it('offers Use server default for a household with its own budget and clears it', async () => {
    const deletes: string[] = []
    const app = await open('/admin/households', () => [alder, birch], {
      [`DELETE /api/admin/households/${birch.id}/budget`]: (r) => (deletes.push(new URL(r.url).pathname), new Response(null, { status: 204 })),
    })

    await chooseFromMenu(menuFor(app, 'Birch'), 'Set budget')
    expect(field().value).toBe('3.00')
    press('Use server default')

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(deletes).toEqual([`/api/admin/households/${birch.id}/budget`])
  })

  it('cannot save an empty field and sends nothing when cancelled', async () => {
    const app = await open()

    await chooseFromMenu(menuFor(app, 'Alder'), 'Set budget')
    app.type(field(), '')
    await app.settle()
    expect([...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Save')!.disabled).toBe(true)
    press('Cancel')

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(app.requests.filter((r) => r.method !== 'GET')).toHaveLength(0)
  })

  it('shows the server’s refusal in the dialog and keeps it open', async () => {
    const app = await open('/admin/households', () => [alder, birch], {
      [`PUT /api/admin/households/${alder.id}/budget`]: () => makeProblemResponse(400, 'budget-invalid', 'A budget is from $0 to $10,000, in whole cents.'),
    })

    await chooseFromMenu(menuFor(app, 'Alder'), 'Set budget')
    app.type(field(), '1.005')
    press('Save')

    await expectToast('A budget is from $0 to $10,000, in whole cents.')
  })
})

describe('setting a household’s storage quota', () => {
  const noLimit = () => findDialog()!.querySelector<HTMLInputElement>('input[type="checkbox"], [role="checkbox"]')

  it('opens with the quota it has, the one sentence and no Use server default without its own quota', async () => {
    const app = await open()

    await chooseFromMenu(menuFor(app, 'Alder'), 'Set storage quota')

    expect(dialogText()).toContain('Storage quota for Alder')
    expect(dialogText()).toContain('At the quota, new uploads are refused.')
    expect(field().value).toBe('1024')
    expect([...findDialog()!.querySelectorAll('button')].map((b) => b.textContent?.trim())).toContain('Save')
    expect(dialogText()).not.toContain('Use server default')
  })

  it('saves the megabytes typed and shows the list again', async () => {
    const puts: unknown[] = []
    let own = alder
    const app = await open('/admin/households', () => [own, birch], {
      [`PUT /api/admin/households/${alder.id}/storage-quota`]: async (r) => {
        puts.push(await r.json())
        own = { ...alder, storageQuotaBytes: 2 * 1_048_576, hasOwnStorageQuota: true }
        return new Response(null, { status: 204 })
      },
    })

    await chooseFromMenu(menuFor(app, 'Alder'), 'Set storage quota')
    app.type(field(), '2')
    press('Save')

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(puts).toEqual([{ mb: 2 }])
    await vi.waitFor(() => expect(readText(findAllRows(app)[0]!.querySelector('[data-household-storage]'))).toBe('212 MB of 2 MB stored'))
    expect(readText(findAllRows(app)[0])).toContain('Own quota')
  })

  it('sends no limit as null, with the field disabled, for a household that has none', async () => {
    const puts: unknown[] = []
    const app = await open('/admin/households', () => [alder, birch], {
      [`PUT /api/admin/households/${birch.id}/storage-quota`]: async (r) => (puts.push(await r.json()), new Response(null, { status: 204 })),
    })

    await chooseFromMenu(menuFor(app, 'Birch'), 'Set storage quota')
    expect(field().disabled).toBe(true)
    expect(field().value).toBe('')
    press('Save')

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(puts).toEqual([{ mb: null }])
  })

  it('turns the field off when No limit is ticked and sends null', async () => {
    const puts: unknown[] = []
    const app = await open('/admin/households', () => [alder, birch], {
      [`PUT /api/admin/households/${alder.id}/storage-quota`]: async (r) => (puts.push(await r.json()), new Response(null, { status: 204 })),
    })

    await chooseFromMenu(menuFor(app, 'Alder'), 'Set storage quota')
    noLimit()!.click()
    await app.settle()
    expect(field().disabled).toBe(true)
    press('Save')

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(puts).toEqual([{ mb: null }])
  })

  it('offers Use server default for a household with its own quota and clears it', async () => {
    const deletes: string[] = []
    const app = await open('/admin/households', () => [alder, birch], {
      [`DELETE /api/admin/households/${birch.id}/storage-quota`]: (r) => (deletes.push(new URL(r.url).pathname), new Response(null, { status: 204 })),
    })

    await chooseFromMenu(menuFor(app, 'Birch'), 'Set storage quota')
    press('Use server default')

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(deletes).toEqual([`/api/admin/households/${birch.id}/storage-quota`])
  })

  it('cannot save a field that is not whole megabytes from 1 to 1,048,576', async () => {
    const app = await open()

    await chooseFromMenu(menuFor(app, 'Alder'), 'Set storage quota')
    app.type(field(), '1.5')
    await app.settle()
    expect([...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Save')!.disabled).toBe(true)
    app.type(field(), '2000000')
    await app.settle()
    expect([...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Save')!.disabled).toBe(true)
    expect(app.requests.filter((r) => r.method !== 'GET')).toHaveLength(0)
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
    expect([...findDialog()!.querySelectorAll('button')].map((b) => b.textContent?.trim())).toEqual(['Cancel', 'Suspend'])
    expect(puts).toEqual([])
    press('Suspend')

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(puts).toEqual([`/api/admin/households/${alder.id}/suspended`])
    await vi.waitFor(() => expect(readText(findAllRows(app)[0])).toContain('Suspended'))
  })

  it('sends nothing when cancelled', async () => {
    const app = await open()

    await chooseFromMenu(menuFor(app, 'Alder'), 'Suspend')
    press('Cancel')

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(app.requests.filter((r) => r.method !== 'GET')).toHaveLength(0)
  })

  it('shows the server’s refusal in the dialog and keeps it open', async () => {
    const app = await open('/admin/households', () => [alder, birch], {
      [`PUT /api/admin/households/${alder.id}/suspended`]: () => makeProblemResponse(404, 'no-such-household', 'There is no household with that id.'),
    })

    await chooseFromMenu(menuFor(app, 'Alder'), 'Suspend')
    press('Suspend')

    await expectToast('There is no household with that id.')
  })

  it('resumes at once, with nothing asked first', async () => {
    const deletes: string[] = []
    let suspended = true
    const app = await open('/admin/households', () => [alder, { ...birch, suspended }], {
      [`DELETE /api/admin/households/${birch.id}/suspended`]: (r) => ((suspended = false), deletes.push(new URL(r.url).pathname), new Response(null, { status: 204 })),
    })

    await chooseFromMenu(menuFor(app, 'Birch'), 'Resume')

    expect(findDialog()).toBeNull()
    expect(deletes).toEqual([`/api/admin/households/${birch.id}/suspended`])
    await vi.waitFor(() => expect(readText(findAllRows(app)[1])).not.toContain('Suspended'))
  })

  it('reads in Activity as a sentence', () => {
    expect(describeAction('household-suspended')).toBe('Suspended household')
    expect(describeAction('household-resumed')).toBe('Resumed household')
  })
})

describe('deleting a household', () => {
  const sure = () => [...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Delete household')!
  const deletion = (app: Mounted) => app.requests.filter((r) => r.method === 'POST' && new URL(r.url).pathname === `/api/admin/households/${birch.id}/deletion`)

  it('offers Delete only on a suspended household', async () => {
    const app = await open()

    expect((await readMenuEntries(menuFor(app, 'Alder'))).map((e) => e.textContent?.trim())).not.toContain('Delete')
    expect((await readMenuEntries(menuFor(app, 'Birch'))).map((e) => e.textContent?.trim())).toContain('Delete')
  })

  it('badges a household being deleted and offers nothing on its row', async () => {
    const app = await open('/admin/households', () => [alder, { ...birch, deleting: true }])
    const [, second] = findAllRows(app)

    expect(readText(second)).toContain('Deleting')
    expect(readText(second)).not.toContain('Suspended')
    expect(findMenuButton(app.root, 'Actions for Birch')).toBeFalsy()
    expect(findMenuButton(app.root, 'Actions for Alder')).toBeTruthy()
  })

  it('says what goes and who stays, with the singular forms for one', async () => {
    const app = await open()

    await chooseFromMenu(menuFor(app, 'Birch'), 'Delete')

    expect(dialogText()).toContain('Delete Birch?')
    expect(dialogText()).toContain('Deletes 1 recipe, 0 photos and 5 MB of files. Its 1 member keeps their account. There is no undo.')
    expect(dialogText()).toContain('Type Birch to confirm')
  })

  it('says the same in the plural for a household of several', async () => {
    const app = await open('/admin/households', () => [{ ...alder, suspended: true }, birch])

    await chooseFromMenu(menuFor(app, 'Alder'), 'Delete')

    expect(dialogText()).toContain('Deletes 41 recipes, 12 photos and 212 MB of files. Its 2 members keep their accounts. There is no undo.')
  })

  it('keeps Delete household disabled until the name is typed exactly, then sends it and shows Deleting', async () => {
    let deleting = false
    const app = await open('/admin/households', () => [alder, { ...birch, deleting }], {
      [`POST /api/admin/households/${birch.id}/deletion`]: () => ((deleting = true), new Response(null, { status: 202 })),
    })

    await chooseFromMenu(menuFor(app, 'Birch'), 'Delete')
    expect(sure().disabled).toBe(true)
    app.type(field(), 'birch')
    await app.settle()
    expect(sure().disabled).toBe(true)
    app.type(field(), 'Birch')
    await app.settle()
    expect(sure().disabled).toBe(false)
    expect(deletion(app)).toHaveLength(0)
    sure().click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(deletion(app)).toHaveLength(1)
    expect(await deletion(app)[0]!.json()).toEqual({ name: 'Birch' })
    await vi.waitFor(() => expect(readText(findAllRows(app)[1])).toContain('Deleting'))
  })

  it('sends nothing when cancelled', async () => {
    const app = await open()

    await chooseFromMenu(menuFor(app, 'Birch'), 'Delete')
    press('Cancel')

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(app.requests.filter((r) => r.method !== 'GET')).toHaveLength(0)
  })

  it('shows the server’s refusal in the dialog and keeps it open', async () => {
    const app = await open('/admin/households', () => [alder, birch], {
      [`POST /api/admin/households/${birch.id}/deletion`]: () => makeProblemResponse(409, 'household-not-suspended', 'Suspend the household first.'),
    })

    await chooseFromMenu(menuFor(app, 'Birch'), 'Delete')
    app.type(field(), 'Birch')
    await app.settle()
    sure().click()

    await expectToast('Suspend the household first.')
  })

  it('goes on to signing in again when the API asks for it, and asks again by itself after a passkey', async () => {
    let calls = 0
    const app = await open('/admin/households', () => [alder, birch], {
      [`POST /api/admin/households/${birch.id}/deletion`]: () => (++calls === 1 ? makeProblemResponse(403, 'sign-in-again', 'Sign in again to continue.') : new Response(null, { status: 202 })),
      'POST /api/auth/sign-in/finish': () => Response.json(admin),
    })

    await chooseFromMenu(menuFor(app, 'Birch'), 'Delete')
    app.type(field(), 'Birch')
    await app.settle()
    sure().click()
    await vi.waitFor(() => expect(dialogText()).toContain('For your safety, sign in again to continue.'))

    press('Use a passkey')

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(calls).toBe(2)
  })

  it('reads in Activity as a sentence', () => {
    expect(describeAction('household-deleted')).toBe('Deleted household')
  })
})

describe('the Activity words for budgets', () => {
  it('reads each action as a sentence', () => {
    expect(describeAction('model-budget-default-set')).toBe('Set the model budget default')
    expect(describeAction('household-budget-set')).toBe('Set a household budget')
    expect(describeAction('household-budget-cleared')).toBe('Cleared a household budget')
  })
})

describe('the Activity words for storage quotas', () => {
  it('reads each action as a sentence', () => {
    expect(describeAction('storage-quota-default-set')).toBe('Set the storage quota default')
    expect(describeAction('household-storage-quota-set')).toBe('Set a household storage quota')
    expect(describeAction('household-storage-quota-cleared')).toBe('Cleared a household storage quota')
  })
})
