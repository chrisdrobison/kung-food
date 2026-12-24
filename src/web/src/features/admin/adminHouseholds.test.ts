import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AdminHousehold, AdminHouseholdList } from '@/api'
import { cook, makeProblemResponse, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { expectToast, pressUndo, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findRequests, readText } from '@/test/queries'

let browser: ReturnType<typeof stubPasskeyBrowser>
const apps: { unmount(): void }[] = []
const GB = 1024 ** 3

const makeHousehold = (changes: Partial<AdminHousehold> = {}): AdminHousehold => ({
  id: 'a0000000-0000-4000-8000-000000000001',
  name: 'Alder',
  ownerEmails: ['ada@example.com', 'ben@example.com', 'cy@example.com'],
  memberCount: 4,
  eaterCount: 5,
  recipeCount: 148,
  recipePhotoCount: 96,
  spentUsd: 4.8,
  budgetUsd: 5,
  hasOwnBudget: false,
  createdAt: '2026-11-02T12:00:00Z',
  suspended: false,
  deleting: false,
  storageUsedBytes: 4.7 * GB,
  storageQuotaBytes: 5 * GB,
  hasOwnStorageQuota: false,
  budgetUse: 'close',
  storageUse: 'close',
  defaultBudgetUsd: 5,
  defaultStorageQuotaBytes: 5 * GB,
  ...changes,
})
const makeBirch = (changes: Partial<AdminHousehold> = {}) =>
  makeHousehold({ id: 'a0000000-0000-4000-8000-000000000002', name: 'Birch', ownerEmails: [], memberCount: 1, budgetUsd: 0, storageUsedBytes: 860 * 1024 ** 2, storageQuotaBytes: null, budgetUse: 'fine', storageUse: 'fine', ...changes })

const admin = { ...cook, displayName: 'Ana', isInstanceAdmin: true }
type Extra = Record<string, (request: Request) => Response | Promise<Response>>

/** The server: a list of households, one of them also answered by id, changed by the calls a test allows. */
async function open(path = '/admin/households', households: () => AdminHousehold[] = () => [makeHousehold(), makeBirch()], extra: Extra = {}) {
  const byId = Object.fromEntries(
    households().map((h) => [`GET /api/admin/households/${h.id}`, () => Response.json(households().find((now) => now.id === h.id))]),
  )
  const app = await mountRoutedApp(
    path,
    {
      'GET /api/auth/me': () => Response.json(admin),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
      'GET /api/admin/households': () => Response.json({ households: households(), total: households().length, page: 1, pageSize: 50 } satisfies AdminHouseholdList),
      ...byId,
      ...extra,
    },
    true,
  )
  apps.push(app)
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const id = makeHousehold().id
const findRows = (app: Mounted) => [...app.root.querySelectorAll<HTMLElement>('[data-household]')]
const findPanel = () => document.body.querySelector<HTMLElement>('[data-household-panel]')?.closest<HTMLElement>('[role="dialog"]') ?? null
const findButton = (label: string, within: ParentNode | null = findPanel()) =>
  [...(within?.querySelectorAll('button') ?? [])].find((b) => readText(b) === label)
const press = (label: string) => findButton(label)!.click()
const choose = (label: string, value: string) => findPanel()!.querySelector<HTMLElement>(`[role="radiogroup"][aria-label="${label}"] [data-value="${value}"]`)!.click()
const findField = (name: string) => findPanel()!.querySelector<HTMLInputElement>(`input[name="${name}"]`)!
const sent = (app: Mounted) => app.requests.filter((r) => r.method !== 'GET')

async function openPanel(app: Mounted, row = 0) {
  findRows(app)[row]!.click()
  await vi.waitFor(() => expect(findPanel()).not.toBeNull())
}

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

describe('the Households list', () => {
  it('shows each household with its first owner, how many more, its members and both uses', async () => {
    const app = await open()

    const [first, second] = findRows(app)
    expect(readText(first)).toContain('ada@example.com and 2 more, 4 members')
    expect(readText(first!.querySelector('[data-household-ai-use]'))).toBe('AI $4.80 of $5')
    expect(readText(first!.querySelector('[data-household-storage-use]'))).toBe('4.7 GB of 5 GB')
    expect([...first!.querySelectorAll('[data-meter]')].map((m) => m.getAttribute('data-use'))).toEqual(['close', 'close'])
    expect(readText(second)).toContain('No owner, 1 member')
    expect(readText(second!.querySelector('[data-household-ai-use]'))).toBe('AI off')
    expect(readText(second!.querySelector('[data-household-storage-use]'))).toBe('860 MB, no limit')
    expect(second!.querySelector('[data-household-storage-use] [data-meter]')).toBeNull()
  })

  it('marks a suspended household and one being deleted', async () => {
    const app = await open('/admin/households', () => [makeHousehold({ suspended: true }), makeBirch({ suspended: true, deleting: true })])

    const [first, second] = findRows(app)
    expect(readText(first)).toContain('Suspended')
    expect(readText(second)).toContain('Deleting')
    expect(readText(second)).not.toContain('Suspended')
  })

  it('keeps the search and the order in the address', async () => {
    const app = await open('/admin/households?page=2')

    app.type(app.input('Search a name or email'), ' birch ')
    app.input('Search a name or email').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))
    await app.settle()
    const order = app.root.querySelector<HTMLSelectElement>('select')!
    expect([...order.options].map((o) => o.textContent)).toEqual(['Newest', 'Most AI', 'Most stored'])
    order.value = 'storage'
    order.dispatchEvent(new Event('change', { bubbles: true }))
    await app.settle()

    expect(app.where().query).toEqual({ search: 'birch', sort: 'storage' })
    expect(new URL(findRequests(app, 'GET', '/api/admin/households').at(-1)!.url).search).toBe('?search=birch&sort=storage&page=1')
  })

  it('says what no household matches, and that the list could not be loaded', async () => {
    const none = await open('/admin/households?search=zed', () => [])
    expect(readText(none.root)).toContain('No households match “zed”.')

    const broken = await open('/admin/households', undefined, { 'GET /api/admin/households': () => makeProblemResponse(500, 'server-error', 'Broken.') })
    expect(readText(broken.root)).toContain('Could not load the households.')
  })
})

describe('the household panel', () => {
  it('opens from its row with the address saying which, and marks the row', async () => {
    const app = await open()

    await openPanel(app)

    expect(app.where().query).toEqual({ open: id })
    expect(findRows(app)[0]!.getAttribute('aria-current')).toBe('true')
    const words = readText(findPanel())
    expect(words).toContain('Ownersada@example.comben@example.comcy@example.com')
    expect(words).toContain('People4 members, 5 people to cook for')
    expect(words).toContain('Holds148 recipes, 96 photos')
    expect(words).toContain('Since2 November 2026')
    expect(words).toContain('$4.80 used this month')
    expect(words).toContain('Default, $5')
    expect(words).toContain('Default, 5 GB')
  })

  it('shows for a household not on the page when its address is opened, and Back closes it', async () => {
    const app = await open('/admin/households', () => [makeHousehold()], {
      'GET /api/admin/households/far': () => Response.json(makeHousehold({ id: 'far', name: 'Far house' })),
    })

    await app.router.push('/admin/households?open=far')
    await vi.waitFor(() => expect(readText(findPanel())).toContain('Far house'))

    app.router.back()
    await app.settle()

    expect(app.where().query).toEqual({})
    await vi.waitFor(() => expect(findPanel()).toBeNull())
  })

  it('says an unknown household is not there and takes it out of the address', async () => {
    const app = await open('/admin/households?open=gone', undefined, {
      'GET /api/admin/households/gone': () => makeProblemResponse(404, 'no-such-household', 'There is no household with that id.'),
    })

    await expectToast('There is no household with that id.')
    expect(app.where().query).toEqual({})
  })

  it('closes with Close and gives focus back to the row', async () => {
    const app = await open()
    findRows(app)[0]!.focus()
    await openPanel(app)

    press('Close')

    await vi.waitFor(() => expect(findPanel()).toBeNull())
    expect(app.where().query).toEqual({})
    await vi.waitFor(() => expect(document.activeElement).toBe(findRows(app)[0]))
  })

  it('sends only the AI limit when only that changed, and shows it in the row and the panel', async () => {
    let household = makeHousehold()
    const app = await open('/admin/households', () => [household], {
      [`PUT /api/admin/households/${id}/budget`]: () => {
        household = makeHousehold({ budgetUsd: 10, hasOwnBudget: true, budgetUse: 'fine' })
        return new Response(null, { status: 204 })
      },
    })
    await openPanel(app)
    expect(findButton('Save')!.disabled).toBe(true)

    choose('AI a month', 'own')
    await app.settle()
    expect(readText(findPanel())).toContain('$0 turns AI off.')
    app.type(findField('own-amount'), '10')
    await app.settle()
    press('Save')

    await vi.waitFor(() => expect(readText(findRows(app)[0])).toContain('AI $4.80 of $10'))
    expect(sent(app).map((r) => r.method)).toEqual(['PUT'])
    expect(await sent(app)[0]!.json()).toEqual({ usd: 10 })
    expect(findField('own-amount').value).toBe('10')
    expect(findButton('Save')!.disabled).toBe(true)
  })

  it('drops the own AI limit when Default is chosen', async () => {
    const app = await open('/admin/households', () => [makeHousehold({ hasOwnBudget: true, budgetUsd: 9 })], {
      [`DELETE /api/admin/households/${id}/budget`]: () => new Response(null, { status: 204 }),
    })
    await openPanel(app)

    choose('AI a month', 'default')
    await app.settle()
    press('Save')

    await vi.waitFor(() => expect(sent(app).map((r) => r.method)).toEqual(['DELETE']))
  })

  it('keeps the saved AI limit, the panel and what was typed when the storage is refused', async () => {
    let household = makeHousehold()
    const app = await open('/admin/households', () => [household], {
      [`PUT /api/admin/households/${id}/budget`]: () => {
        household = makeHousehold({ budgetUsd: 10, hasOwnBudget: true })
        return new Response(null, { status: 204 })
      },
      [`PUT /api/admin/households/${id}/storage-quota`]: () => makeProblemResponse(400, 'storage-quota-invalid', 'Storage is from 1 MB to 1 TB.'),
    })
    await openPanel(app)
    choose('AI a month', 'own')
    choose('Storage', 'own')
    await app.settle()
    app.type(findField('own-amount'), '10')
    app.type(findField('own-storage'), '2')
    await app.settle()

    press('Save')

    await expectToast('Storage is from 1 MB to 1 TB.')
    await vi.waitFor(() => expect(readText(findRows(app)[0])).toContain('AI $4.80 of $10'))
    expect(sent(app).map((r) => new URL(r.url).pathname.split('/').at(-1))).toEqual(['budget', 'storage-quota'])
    expect(await sent(app)[1]!.json()).toEqual({ mb: 2048 })
    expect(findField('own-storage').value).toBe('2')
    expect(findButton('Save')!.disabled).toBe(false)
  })

  it('sends no limit for storage, and cannot save an amount that is not one', async () => {
    const app = await open('/admin/households', undefined, {
      [`PUT /api/admin/households/${id}/storage-quota`]: () => new Response(null, { status: 204 }),
    })
    await openPanel(app)
    choose('AI a month', 'own')
    await app.settle()
    app.type(findField('own-amount'), 'lots')
    await app.settle()
    expect(findButton('Save')!.disabled).toBe(true)

    choose('AI a month', 'default')
    choose('Storage', 'none')
    await app.settle()
    press('Save')

    await vi.waitFor(() => expect(sent(app)).toHaveLength(1))
    expect(await sent(app)[0]!.json()).toEqual({ mb: null })
  })
})

describe('suspending from the panel', () => {
  function makeServer() {
    let suspended = false
    return {
      households: () => [makeHousehold({ suspended })],
      calls: {
        [`PUT /api/admin/households/${id}/suspended`]: () => ((suspended = true), new Response(null, { status: 204 })),
        [`DELETE /api/admin/households/${id}/suspended`]: () => ((suspended = false), new Response(null, { status: 204 })),
      },
    }
  }

  it('suspends on one press, offers Resume and Delete for good with focus on Resume, and Undo resumes', async () => {
    const server = makeServer()
    const app = await open('/admin/households', server.households, server.calls)
    await openPanel(app)
    findButton('Suspend')!.focus()

    press('Suspend')

    await vi.waitFor(() => expect(findButton('Resume')).toBeDefined())
    expect(findButton('Suspend')).toBeUndefined()
    expect(findButton('Delete for good')).toBeDefined()
    expect(document.activeElement).toBe(findButton('Resume'))
    await expectToast('Alder is suspended.')

    await pressUndo()

    await vi.waitFor(() => expect(findButton('Suspend')).toBeDefined())
    expect(sent(app).map((r) => r.method)).toEqual(['PUT', 'DELETE'])
    expect(findButton('Delete for good')).toBeUndefined()
  })

  it('keeps what was typed when the household is suspended', async () => {
    const server = makeServer()
    const app = await open('/admin/households', server.households, server.calls)
    await openPanel(app)
    choose('AI a month', 'own')
    await app.settle()
    app.type(findField('own-amount'), '12')

    press('Suspend')

    await vi.waitFor(() => expect(findButton('Resume')).toBeDefined())
    expect(findField('own-amount').value).toBe('12')
  })

  it('says a household being deleted is, and offers nothing', async () => {
    const app = await open('/admin/households', () => [makeHousehold({ suspended: true, deleting: true })])
    await openPanel(app)

    expect(readText(findPanel())).toContain('It is being deleted.')
    expect([...findPanel()!.querySelectorAll('button')].map((b) => readText(b) || b.getAttribute('aria-label'))).toEqual(['Close', 'Close'])
  })
})

describe('deleting a household from the panel', () => {
  const findSure = () => findButton('Delete household', document.body)!

  async function openDeletion(extra: Extra) {
    const app = await open('/admin/households', () => [makeHousehold({ suspended: true })], extra)
    await openPanel(app)
    press('Delete for good')
    await vi.waitFor(() => expect(readText(document.body)).toContain('Delete Alder?'))
    return app
  }

  it('asks for the name, then for a sign-in again, and deletes after a passkey', async () => {
    let calls = 0
    const app = await openDeletion({
      [`POST /api/admin/households/${id}/deletion`]: () =>
        ++calls === 1 ? makeProblemResponse(403, 'sign-in-again', 'Sign in again to continue.') : new Response(null, { status: 202 }),
      'POST /api/auth/sign-in/begin': () => Response.json({ challenge: 'BAUG' }),
      'POST /api/auth/sign-in/finish': () => Response.json(admin),
    })
    expect(readText(document.body)).toContain('Deletes 148 recipes, 96 photos and 4.7 GB of files. Its 4 members keep their accounts. There is no undo.')
    expect(findSure().disabled).toBe(true)
    app.type(document.body.querySelector<HTMLInputElement>('input[name="confirm-name"]')!, 'Alder')
    await app.settle()

    findSure().click()
    await vi.waitFor(() => expect(readText(document.body)).toContain('For your safety, sign in again to continue.'))
    findButton('Use a passkey', document.body)!.click()

    await vi.waitFor(() => expect(calls).toBe(2))
  })
})

/** An answer that waits until the test lets it go. */
function makeGate() {
  let release = () => {}
  const passed = new Promise<void>((resolve) => (release = resolve))
  return { passed, release }
}
const done = () => new Response(null, { status: 204 })
const closePanel = async () => {
  press('Close')
  await vi.waitFor(() => expect(findPanel()).toBeNull())
}
const findUndo = () => findButton('Undo', document.body)
const expectNoDialogLeft = async (app: Mounted) => {
  await vi.waitFor(() => expect(document.body.querySelector('[role="dialog"], [role="alertdialog"]')).toBeNull())
  expect(document.body.style.pointerEvents).not.toBe('none')
  expect(document.body.style.overflow).not.toBe('hidden')
  expect(app.root.closest('[aria-hidden="true"], [inert]')).toBeNull()
}

describe('what the household panel leaves behind', () => {
  it('closes its deletion dialog with Back, and does not show it for the next household', async () => {
    const app = await open('/admin/households', () => [makeHousehold({ suspended: true }), makeBirch({ suspended: true })])
    await openPanel(app)
    press('Delete for good')
    await vi.waitFor(() => expect(readText(document.body)).toContain('Delete Alder?'))

    app.router.back()
    await app.settle()

    await expectNoDialogLeft(app)
    await openPanel(app, 1)
    expect(readText(document.body)).not.toContain('Delete Birch?')
  })

  it('starts from what is saved when it is opened again', async () => {
    const app = await open()
    await openPanel(app)
    choose('AI a month', 'own')
    await app.settle()
    app.type(findField('own-amount'), '500')
    await app.settle()
    await closePanel()

    await openPanel(app)

    expect(findPanel()!.querySelector('[data-value="default"]')!.getAttribute('aria-checked')).toBe('true')
    expect(findButton('Save')!.disabled).toBe(true)
  })

  it('opens from an address with the id in capitals', async () => {
    await open(`/admin/households?open=${id.toUpperCase()}`)

    await vi.waitFor(() => expect(readText(findPanel())).toContain('Alder'))
  })
})

describe('saving from the panel', () => {
  it.each(['-1', '4.555', '10001', '1e3', '0x10', 'Infinity'])('cannot save an AI limit of “%s”', async (value) => {
    const app = await open()
    await openPanel(app)
    choose('AI a month', 'own')
    await app.settle()

    app.type(findField('own-amount'), value)
    await app.settle()

    expect(findButton('Save')!.disabled).toBe(true)
  })

  /** A server that holds the AI limit back until the gate is released. */
  function makeSlowServer(answer: () => Response = done) {
    let household = makeHousehold()
    const gate = makeGate()
    return {
      release: gate.release,
      households: () => [household, makeBirch()],
      calls: {
        [`PUT /api/admin/households/${id}/budget`]: async () => {
          await gate.passed
          const response = answer()
          if (response.ok) household = makeHousehold({ budgetUsd: 10, hasOwnBudget: true })
          return response
        },
      },
    }
  }

  async function saveOwnAmount(app: Mounted, amount: string) {
    await openPanel(app)
    choose('AI a month', 'own')
    await app.settle()
    app.type(findField('own-amount'), amount)
    await app.settle()
    press('Save')
    await app.settle()
  }

  it('keeps what is typed while saving, and writes the saved part as it was saved', async () => {
    const server = makeSlowServer()
    const app = await open('/admin/households', server.households, server.calls)
    await saveOwnAmount(app, '10.00')
    choose('Storage', 'own')
    await app.settle()
    app.type(findField('own-storage'), '8')

    server.release()

    await vi.waitFor(() => expect(findField('own-amount').value).toBe('10'))
    expect(findField('own-storage').value).toBe('8')
    expect(findButton('Save')!.disabled).toBe(false)
  })

  it('keeps a choice taken back while the save is running', async () => {
    const server = makeSlowServer()
    const app = await open('/admin/households', server.households, server.calls)
    await saveOwnAmount(app, '10')
    choose('AI a month', 'default')

    server.release()

    await vi.waitFor(() => expect(readText(findRows(app)[0])).toContain('AI $4.80 of $10'))
    await app.settle()
    expect(findPanel()!.querySelector('[data-value="default"]')!.getAttribute('aria-checked')).toBe('true')
  })

  it('shows Save working while a save runs, and not for Suspend', async () => {
    const server = makeSlowServer()
    const suspension = makeGate()
    const app = await open('/admin/households', server.households, {
      ...server.calls,
      [`PUT /api/admin/households/${id}/suspended`]: async () => (await suspension.passed, done()),
    })
    const findSpinner = () => findButton('Save')!.querySelector('[class*="animate-spin"]')
    await openPanel(app)
    press('Suspend')
    await app.settle()
    expect(findSpinner()).toBeNull()
    suspension.release()
    await expectToast('Alder is suspended.')
    await closePanel()

    await saveOwnAmount(app, '10')

    expect(findSpinner()).not.toBeNull()
    server.release()
    await vi.waitFor(() => expect(findSpinner()).toBeNull())
  })

  it('names the household when its save fails after the panel was closed', async () => {
    const server = makeSlowServer(() => makeProblemResponse(400, 'budget-invalid', 'Not that amount.'))
    const app = await open('/admin/households', server.households, server.calls)
    await saveOwnAmount(app, '10')
    await closePanel()

    server.release()

    await expectToast('Alder: Not that amount.')
  })

  /** A server whose reads of the household fail once a change was made. */
  async function openWithFailingReload(change: string) {
    let changed = false
    const answer = () => (changed ? makeProblemResponse(500, 'server-error', 'Broken.') : Response.json(makeHousehold()))
    return open('/admin/households', undefined, {
      'GET /api/admin/households': () =>
        changed ? makeProblemResponse(500, 'server-error', 'Broken.') : Response.json({ households: [makeHousehold()], total: 1, page: 1, pageSize: 50 }),
      [`GET /api/admin/households/${id}`]: answer,
      [change]: () => ((changed = true), done()),
    })
  }

  it('keeps what was typed and says so when a saved household cannot be read again', async () => {
    const app = await openWithFailingReload(`PUT /api/admin/households/${id}/budget`)

    await saveOwnAmount(app, '10')

    await expectToast('Saved, but it could not be read again. Reload the page.')
    expect(findField('own-amount').value).toBe('10')
  })

  it('says so when a suspended household cannot be read again, and still offers Undo', async () => {
    const app = await openWithFailingReload(`PUT /api/admin/households/${id}/suspended`)
    await openPanel(app)

    press('Suspend')

    await vi.waitFor(() => expect(readToasts()).toEqual(['Saved, but it could not be read again. Reload the page.', expect.stringContaining('Alder is suspended.')]))
    expect(findUndo()).toBeDefined()
  })

  it('drops the own storage limit when Default is chosen', async () => {
    const app = await open('/admin/households', () => [makeHousehold({ hasOwnStorageQuota: true, storageQuotaBytes: 8 * GB })], {
      [`DELETE /api/admin/households/${id}/storage-quota`]: done,
    })
    await openPanel(app)

    choose('Storage', 'default')
    await app.settle()
    press('Save')

    await vi.waitFor(() => expect(sent(app).map((r) => `${r.method} ${new URL(r.url).pathname.split('/').at(-1)}`)).toEqual(['DELETE storage-quota']))
  })
})

describe('the Undo of a suspension', () => {
  function makeServer() {
    let suspended = false
    return {
      households: () => [makeHousehold({ suspended })],
      calls: {
        [`PUT /api/admin/households/${id}/suspended`]: () => ((suspended = true), done()),
        [`DELETE /api/admin/households/${id}/suspended`]: () => ((suspended = false), done()),
      },
    }
  }

  async function suspendFromPanel() {
    const server = makeServer()
    const app = await open('/admin/households', server.households, server.calls)
    await openPanel(app)
    press('Suspend')
    await vi.waitFor(() => expect(findUndo()).toBeDefined())
    return app
  }

  it('goes when Resume is pressed, and Resume opens the household again', async () => {
    const app = await suspendFromPanel()

    press('Resume')

    await vi.waitFor(() => expect(findButton('Suspend')).toBeDefined())
    await expectToast('Alder is open again.')
    expect(findUndo()).toBeUndefined()
    expect(sent(app).map((r) => r.method)).toEqual(['PUT', 'DELETE'])
  })

  it('goes on leaving Households', async () => {
    const app = await suspendFromPanel()

    await app.router.push('/admin/limits')
    await app.settle()

    await vi.waitFor(() => expect(findUndo()).toBeUndefined())
  })

  it('shows the server’s sentence when Suspend is refused, and leaves the household as it was', async () => {
    const app = await open('/admin/households', undefined, {
      [`PUT /api/admin/households/${id}/suspended`]: () => makeProblemResponse(409, 'own-household', 'You cannot suspend your own household.'),
    })
    await openPanel(app)

    press('Suspend')

    await expectToast('You cannot suspend your own household.')
    expect(readToasts()).toHaveLength(1)
    expect(findButton('Suspend')).toBeDefined()
    expect(findButton('Resume')).toBeUndefined()
  })
})

describe('a deletion that does not happen', () => {
  async function askToDelete(extra: Extra = {}) {
    const app = await open('/admin/households', () => [makeHousehold({ suspended: true })], extra)
    await openPanel(app)
    press('Delete for good')
    await vi.waitFor(() => expect(readText(document.body)).toContain('Delete Alder?'))
    app.type(document.body.querySelector<HTMLInputElement>('input[name="confirm-name"]')!, 'Alder')
    await app.settle()
    return app
  }

  it('keeps the dialog and shows the sentence when refused', async () => {
    await askToDelete({
      [`POST /api/admin/households/${id}/deletion`]: () => makeProblemResponse(409, 'household-not-suspended', 'Suspend it first.'),
    })

    findButton('Delete household', document.body)!.click()

    await expectToast('Suspend it first.')
    expect(readText(document.body)).toContain('Delete Alder?')
  })

  it('sends nothing when cancelled', async () => {
    const app = await askToDelete()

    findButton('Cancel', document.body)!.click()

    await vi.waitFor(() => expect(readText(document.body)).not.toContain('Delete Alder?'))
    expect(sent(app)).toHaveLength(0)
  })
})

describe('a use that rounds to its limit', () => {
  it('says “almost” in the row while it is only close', async () => {
    const app = await open('/admin/households', () => [makeHousehold({ spentUsd: 4.996, storageUsedBytes: 4.96 * GB })])

    const [row] = findRows(app)
    expect(readText(row!.querySelector('[data-household-ai-use]'))).toBe('AI almost $5 of $5')
    expect(readText(row!.querySelector('[data-household-storage-use]'))).toBe('almost 5 GB of 5 GB')
  })
})

const birchId = makeBirch().id
const sleep = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms))
const signInAgain = () => makeProblemResponse(403, 'sign-in-again', 'Sign in again to continue.')
const accepted = () => new Response(null, { status: 202 })
const findDialogButton = (label: string) => findButton(label, document.body)!

/** Two suspended households whose deletion answers as the test says. */
async function openTwoSuspended(deletion: () => Response | Promise<Response>, extra: Extra = {}) {
  let deleting = false
  const app = await open('/admin/households', () => [makeHousehold({ suspended: true, deleting }), makeBirch({ suspended: true })], {
    [`POST /api/admin/households/${id}/deletion`]: async () => {
      const response = await deletion()
      deleting = response.ok
      return response
    },
    [`POST /api/admin/households/${birchId}/deletion`]: accepted,
    'POST /api/auth/sign-in/begin': () => Response.json({ challenge: 'BAUG' }),
    ...extra,
  })
  return app
}

async function confirmDeletion(app: Mounted) {
  press('Delete for good')
  await vi.waitFor(() => expect(readText(document.body)).toContain('Delete Alder?'))
  app.type(document.body.querySelector<HTMLInputElement>('input[name="confirm-name"]')!, 'Alder')
  await app.settle()
  findDialogButton('Delete household').click()
  await app.settle()
}

const listDeletions = (app: Mounted) => sent(app).map((r) => new URL(r.url).pathname).filter((path) => path.endsWith('/deletion'))

describe('a deletion that is left behind', () => {
  async function askForSignIn() {
    const signIn = makeGate()
    let calls = 0
    const app = await openTwoSuspended(() => (++calls === 1 ? signInAgain() : accepted()), {
      'POST /api/auth/sign-in/finish': async () => (await signIn.passed, Response.json(admin)),
    })
    await openPanel(app, 1)
    findRows(app)[0]!.click()
    await vi.waitFor(() => expect(readText(findPanel())).toContain('4 members, 5 people'))
    await vi.waitFor(() => expect(app.where().query).toEqual({ open: id }))
    await confirmDeletion(app)
    await vi.waitFor(() => expect(findDialogButton('Use a passkey')).toBeDefined())
    findDialogButton('Use a passkey').click()
    await app.settle()
    return { app, release: signIn.release }
  }

  it('never deletes the household the panel moved to while signing in again', async () => {
    const { app, release } = await askForSignIn()
    app.router.back()
    await vi.waitFor(() => expect(app.where().query).toEqual({ open: birchId }))

    release()
    await sleep(50)

    expect(listDeletions(app)).toEqual([`/api/admin/households/${id}/deletion`])
  })

  it('does not happen once signing in again is cancelled', async () => {
    const { app, release } = await askForSignIn()
    findDialogButton('Cancel').click()
    await vi.waitFor(() => expect(readText(document.body)).not.toContain('For your safety'))

    release()
    await sleep(50)

    expect(listDeletions(app)).toHaveLength(1)
  })

  async function leaveWhileDeleting(answer: () => Response, extra: Extra = {}) {
    const gate = makeGate()
    const app = await openTwoSuspended(async () => (await gate.passed, answer()), extra)
    await openPanel(app)
    await confirmDeletion(app)
    expect(findDialogButton('Cancel').disabled).toBe(true)
    app.router.back()
    await vi.waitFor(() => expect(findPanel()).toBeNull())
    return { app, release: gate.release }
  }

  it('holds Cancel while it runs, and still shows the row as Deleting when its panel has gone', async () => {
    const { app, release } = await leaveWhileDeleting(accepted)

    release()

    await vi.waitFor(() => expect(readText(findRows(app)[0])).toContain('Deleting'))
  })

  it('names the household when it is refused after its panel has gone', async () => {
    const { release } = await leaveWhileDeleting(() => makeProblemResponse(409, 'x', 'Suspend it first.'))

    release()

    await expectToast('Alder: Suspend it first.')
  })

  it('says nothing of signing in again once its dialog has gone', async () => {
    const { release } = await leaveWhileDeleting(signInAgain)

    release()
    await sleep(50)

    expect(readToasts()).toEqual([])
    expect(document.body.querySelector('[role="dialog"]')).toBeNull()
  })

  it('leaves focus and the panel of another household alone', async () => {
    const gate = makeGate()
    const app = await openTwoSuspended(async () => (await gate.passed, accepted()))
    await openPanel(app, 1)
    findRows(app)[0]!.click()
    await vi.waitFor(() => expect(readText(findPanel())).toContain('4 members, 5 people'))
    await confirmDeletion(app)
    app.router.back()
    await vi.waitFor(() => expect(app.where().query).toEqual({ open: birchId }))
    await sleep(50)
    const resume = findButton('Resume')!
    resume.focus()

    gate.release()

    await vi.waitFor(() => expect(readText(findRows(app)[0])).toContain('Deleting'))
    await app.settle()
    expect(document.activeElement).toBe(resume)
    expect(readText(findPanel())).toContain('Birch')
  })

  it('takes a waiting Undo offer away', async () => {
    let suspended = false
    const app = await open('/admin/households', () => [makeHousehold({ suspended })], {
      [`PUT /api/admin/households/${id}/suspended`]: () => ((suspended = true), done()),
      [`POST /api/admin/households/${id}/deletion`]: accepted,
    })
    await openPanel(app)
    press('Suspend')
    await vi.waitFor(() => expect(findUndo()).toBeDefined())

    await confirmDeletion(app)

    await vi.waitFor(() => expect(findUndo()).toBeUndefined())
  })

  it('shows the row as Deleting once it is accepted', async () => {
    const app = await openTwoSuspended(accepted)
    await openPanel(app)

    await confirmDeletion(app)

    await vi.waitFor(() => expect(readText(findRows(app)[0])).toContain('Deleting'))
  })
})

describe('a change still running', () => {
  /** Alder and Birch, with Alder's saves and suspensions held until released. */
  async function openSlowPair() {
    const gate = makeGate()
    let suspended = false
    const app = await open('/admin/households', () => [makeHousehold(), makeBirch({ suspended })], {
      [`PUT /api/admin/households/${id}/budget`]: async () => (await gate.passed, done()),
      [`PUT /api/admin/households/${birchId}/suspended`]: () => ((suspended = true), done()),
      [`PUT /api/admin/households/${birchId}/budget`]: done,
    })
    await openPanel(app)
    choose('AI a month', 'own')
    await app.settle()
    app.type(findField('own-amount'), '10')
    await app.settle()
    press('Save')
    await app.settle()
    findRows(app)[1]!.click()
    await vi.waitFor(() => expect(readText(findPanel())).toContain('Birch'))
    return { app, release: gate.release }
  }
  const findSpinner = () => findButton('Save')!.querySelector('[class*="animate-spin"]')

  it('lets another household be suspended and saved, with no spinner there', async () => {
    const { app, release } = await openSlowPair()
    expect(findSpinner()).toBeNull()

    press('Suspend')
    await vi.waitFor(() => expect(findButton('Resume')).toBeDefined())
    choose('AI a month', 'own')
    await app.settle()
    app.type(findField('own-amount'), '7')
    await app.settle()
    press('Save')

    await vi.waitFor(() => expect(sent(app).map((r) => new URL(r.url).pathname)).toContain(`/api/admin/households/${birchId}/budget`))
    release()
  })

  it('holds the same household when its panel is opened again', async () => {
    const { app, release } = await openSlowPair()
    findRows(app)[0]!.click()
    await vi.waitFor(() => expect(readText(findPanel())).toContain('4 members, 5 people'))

    expect(findSpinner()).not.toBeNull()
    press('Suspend')
    await app.settle()

    expect(sent(app)).toHaveLength(1)
    release()
  })

  it('names the household when Suspend is refused after its panel has gone', async () => {
    const gate = makeGate()
    const app = await open('/admin/households', undefined, {
      [`PUT /api/admin/households/${id}/suspended`]: async () => (await gate.passed, makeProblemResponse(409, 'x', 'You cannot suspend it.')),
    })
    await openPanel(app)
    press('Suspend')
    await app.settle()
    await closePanel()

    gate.release()

    await expectToast('Alder: You cannot suspend it.')
  })
})

describe('what the panel does not carry over', () => {
  it('does not take what was typed for one household to the next', async () => {
    const app = await open()
    await openPanel(app)
    choose('AI a month', 'own')
    await app.settle()
    app.type(findField('own-amount'), '500')
    await app.settle()

    findRows(app)[1]!.click()
    await vi.waitFor(() => expect(readText(findPanel())).toContain('Birch'))

    expect(findPanel()!.querySelector('input[name="own-amount"]')).toBeNull()
    expect(findButton('Save')!.disabled).toBe(true)
  })

  it('closes without adding to history, so Back does not open it again', async () => {
    const app = await open()
    await openPanel(app)
    await closePanel()

    app.router.back()
    await app.settle()

    expect(app.where().query).toEqual({})
  })

  it('does not read the list again to open, move or close it', async () => {
    const app = await open()
    await openPanel(app)
    findRows(app)[1]!.click()
    await vi.waitFor(() => expect(readText(findPanel())).toContain('Birch'))
    await closePanel()

    expect(findRequests(app, 'GET', '/api/admin/households')).toHaveLength(1)
  })
})

describe('what was last read of a household', () => {
  const listOf = (households: AdminHousehold[]) => Response.json({ households, total: households.length, page: 1, pageSize: 50 })

  it('stays on its row when the list could not be read again', async () => {
    let suspended = false
    let failures = 0
    const app = await open('/admin/households', undefined, {
      'GET /api/admin/households': () =>
        suspended && failures++ === 0 ? makeProblemResponse(500, 'server-error', 'Broken.') : listOf([makeHousehold({ suspended })]),
      [`GET /api/admin/households/${id}`]: () => Response.json(makeHousehold({ suspended })),
      [`PUT /api/admin/households/${id}/suspended`]: () => ((suspended = true), done()),
    })
    await openPanel(app)
    press('Suspend')
    await vi.waitFor(() => expect(findButton('Resume')).toBeDefined())
    app.router.back()
    await vi.waitFor(() => expect(findPanel()).toBeNull())

    app.router.forward()
    await vi.waitFor(() => expect(findPanel()).not.toBeNull())

    expect(findButton('Resume')).toBeDefined()
  })

  it('is shown when a household off the page is reopened after a change made while closed', async () => {
    let suspended = false
    const gate = makeGate()
    const app = await open('/admin/households', () => [makeBirch()], {
      [`GET /api/admin/households/${id}`]: () => Response.json(makeHousehold({ suspended })),
      [`PUT /api/admin/households/${id}/suspended`]: async () => (await gate.passed, (suspended = true), done()),
    })
    await app.router.push(`/admin/households?open=${id}`)
    await vi.waitFor(() => expect(findButton('Suspend')).toBeDefined())
    press('Suspend')
    await app.settle()
    app.router.back()
    await vi.waitFor(() => expect(findPanel()).toBeNull())
    gate.release()
    await expectToast('Alder is suspended.')

    app.router.forward()

    await vi.waitFor(() => expect(findButton('Resume')).toBeDefined())
  })

  it('is not replaced by an older read that answers later', async () => {
    const gate = makeGate()
    let reads = 0
    const app = await open('/admin/households', () => [makeBirch()], {
      [`GET /api/admin/households/${id}`]: async () => {
        const read = ++reads
        if (read === 2) await gate.passed
        return Response.json(makeHousehold({ suspended: read > 2 }))
      },
      [`PUT /api/admin/households/${id}/suspended`]: done,
    })
    await app.router.push(`/admin/households?open=${id}`)
    await vi.waitFor(() => expect(findButton('Suspend')).toBeDefined())
    press('Suspend')
    await vi.waitFor(() => expect(reads).toBe(2))
    findRows(app)[0]!.click()
    await vi.waitFor(() => expect(readText(findPanel())).toContain('Birch'))
    await app.router.push(`/admin/households?open=${id}`)
    await vi.waitFor(() => expect(findButton('Resume')).toBeDefined())

    gate.release()
    await expectToast('Alder is suspended.')

    expect(findButton('Resume')).toBeDefined()
  })
})

describe('an Undo of another household', () => {
  it('stays when a deletion of this one finishes', async () => {
    const gate = makeGate()
    let suspended = false
    const app = await open('/admin/households', () => [makeHousehold({ suspended: true }), makeBirch({ suspended })], {
      [`POST /api/admin/households/${id}/deletion`]: async () => (await gate.passed, accepted()),
      [`PUT /api/admin/households/${birchId}/suspended`]: () => ((suspended = true), done()),
    })
    await openPanel(app)
    await confirmDeletion(app)
    app.router.back()
    await vi.waitFor(() => expect(findPanel()).toBeNull())
    await openPanel(app, 1)
    press('Suspend')
    await vi.waitFor(() => expect(findUndo()).toBeDefined())
    const reads = findRequests(app, 'GET', '/api/admin/households').length

    gate.release()
    await vi.waitFor(() => expect(findRequests(app, 'GET', '/api/admin/households').length).toBeGreaterThan(reads))
    await app.settle()

    expect(findUndo()).toBeDefined()
  })

  it('stays when Resume is pressed on this one', async () => {
    let suspended = false
    let birchSuspended = true
    const app = await open('/admin/households', () => [makeHousehold({ suspended }), makeBirch({ suspended: birchSuspended })], {
      [`PUT /api/admin/households/${id}/suspended`]: () => ((suspended = true), done()),
      [`DELETE /api/admin/households/${birchId}/suspended`]: () => ((birchSuspended = false), done()),
    })
    await openPanel(app)
    press('Suspend')
    await vi.waitFor(() => expect(findUndo()).toBeDefined())
    findRows(app)[1]!.click()
    await vi.waitFor(() => expect(readText(findPanel())).toContain('Birch'))

    press('Resume')
    await vi.waitFor(() => expect(findButton('Suspend')).toBeDefined())
    await app.settle()

    expect(findUndo()).toBeDefined()
  })
})
