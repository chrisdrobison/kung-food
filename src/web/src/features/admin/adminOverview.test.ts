import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AdminOverview } from '@/api'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

const apps: { unmount(): void }[] = []
const GB = 1024 ** 3

type Household = AdminOverview['householdsToCheck'][number]
const makeHousehold = (changes: Partial<Household> = {}): Household => ({
  id: 'h1',
  name: 'The Okafor house',
  suspended: false,
  spentUsd: 4.8,
  budgetUsd: 5,
  budgetUse: 'close',
  storageUsedBytes: 4.7 * GB,
  storageQuotaBytes: 5 * GB,
  storageUse: 'close',
  ...changes,
})

const makeOverview = (changes: Partial<AdminOverview> = {}): AdminOverview => ({
  accounts: 11,
  disabledAccounts: 1,
  instanceAdmins: 1,
  households: 6,
  suspendedHouseholds: 1,
  signUpMode: 'inviteOnly',
  openSignUpInvites: 1,
  storageUsedBytes: 8.2 * GB,
  spendUsd: 7.65,
  spendMonthStart: '2026-12-01T00:00:00Z',
  modelCeilingUsd: 20,
  modelCeilingUse: 'fine',
  storageCheck: null,
  householdsToCheck: [],
  householdsToCheckTotal: 0,
  ...changes,
})

async function open(overview: AdminOverview, width = 1280) {
  stubViewport(width)
  const app = await mountRoutedApp(
    '/admin',
    {
      'GET /api/auth/me': () => Response.json({ ...cook, isInstanceAdmin: true }),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/admin/overview': () => Response.json(overview),
      'GET /api/admin/activity': () =>
        Response.json({
          entries: [1, 2, 3, 4, 5].map((n) => ({ id: `e${n}`, adminAccountId: 'a', adminEmail: 'sam@example.test', adminName: 'Sam', action: 'household-suspended', targetKind: 'household', targetId: 'h', targetName: `House ${n}`, details: null, at: '2026-12-14T12:00:00Z' })),
          total: 5,
          page: 1,
          pageSize: 50,
        }),
    },
    true,
  )
  apps.push(app)
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const findRows = (app: Mounted) => [...app.root.querySelectorAll('[data-attention-row]')]
const readRows = (app: Mounted) => findRows(app).map((row) => [...row.querySelectorAll('span span')].map((s) => readText(s)))
const readFigure = (app: Mounted, id: string) => readText(app.root.querySelector(`[data-figure="${id}"] a`))

beforeEach(() => {
  localStorage.clear()
})
afterEach(() => apps.splice(0).forEach((app) => app.unmount()))

describe('Worth a look', () => {
  it('says nothing needs a look', async () => {
    const app = await open(makeOverview())

    expect(readText(app.root.querySelector('[data-attention]'))).toBe('Worth a lookNothing needs a look.')
  })

  it('lists the server limit, households at a limit, the storage check, then suspended households', async () => {
    const app = await open(
      makeOverview({
        spendUsd: 20,
        modelCeilingUse: 'reached',
        householdsToCheck: [
          makeHousehold({ id: 'r', name: 'Reached', budgetUse: 'reached', spentUsd: 5 }),
          makeHousehold(),
          makeHousehold({ id: 's', name: 'Test kitchen', suspended: true }),
        ],
        householdsToCheckTotal: 3,
        storageCheck: { ranAt: '2026-12-14T12:00:00Z', missingCount: 2, missingBytes: 10, unrecordedCount: 3, unrecordedBytes: 20 },
      }),
    )

    const rows = readRows(app)
    expect(rows.map((r) => r[0])).toEqual([
      'AI is paused for everyone',
      'Reached has reached its AI limit',
      'The Okafor house is close to its limits',
      '2 stored files are missing',
      "3 stored files are not on the server's list",
      'Test kitchen is suspended',
    ])
    expect(rows[0]![1]).toBe('$20 of $20 used. It starts again on 1 January (UTC).')
    expect(rows[1]![1]).toBe('AI $5 of $5, and 4.7 GB of 5 GB stored')
    expect(rows[2]![1]).toBe('AI $4.80 of $5, and 4.7 GB of 5 GB stored')
    expect(rows[3]![1]).toMatch(/^Found by the storage check, 14 December, \d{2}:00$/)
    expect(rows[5]![1]).toBe('Resume it, or delete it for good')
    expect(findRows(app)[5]!.querySelector('a')!.getAttribute('href')).toBe('/admin/households?open=s')
    expect(findRows(app)[0]!.querySelector('a')!.getAttribute('href')).toBe('/admin/limits')
  })

  it('warns that the whole server is close to its limit, and names only what is not fine', async () => {
    const app = await open(
      makeOverview({
        spendUsd: 18.4,
        modelCeilingUse: 'close',
        householdsToCheck: [makeHousehold({ budgetUse: 'fine', storageUse: 'reached', storageUsedBytes: 5 * GB })],
        householdsToCheckTotal: 1,
      }),
    )

    expect(readRows(app)).toEqual([
      ['AI for the whole server is close to its limit', '$18.40 of $20 this month'],
      ['The Okafor house has reached its storage limit', '5 GB of 5 GB stored'],
    ])
  })

  it('says “almost” for a use that rounds to its limit while it is only close', async () => {
    const app = await open(
      makeOverview({
        spendUsd: 19.996,
        modelCeilingUse: 'close',
        householdsToCheck: [makeHousehold({ spentUsd: 4.996, storageUsedBytes: 4.96 * GB })],
        householdsToCheckTotal: 1,
      }),
    )

    expect(readRows(app).map((r) => r[1])).toEqual(['almost $20 of $20 this month', 'AI almost $5 of $5, and almost 5 GB of 5 GB stored'])
  })

  it('says how many more households there are than it lists', async () => {
    const app = await open(
      makeOverview({ householdsToCheck: Array.from({ length: 10 }, (_, n) => makeHousehold({ id: `h${n}` })), householdsToCheckTotal: 12 }),
    )

    expect(findRows(app)).toHaveLength(10)
    expect(readText(app.root.querySelector('[data-attention]'))).toContain('And 2 more households')
  })

  it('opens the storage check from its row', async () => {
    const app = await open(makeOverview({ storageCheck: { ranAt: '2026-12-14T12:00:00Z', missingCount: 2, missingBytes: 3 * 1024 ** 2, unrecordedCount: 0, unrecordedBytes: 0 } }))

    findRows(app)[0]!.querySelector('button')!.click()

    await vi.waitFor(() => expect(readText(document.body.querySelector('[data-storage-check-panel]'))).toContain('Missing files2, 3 MB'))
    expect(readText(document.body.querySelector('[data-storage-check-panel]'))).toContain("Files not on the server's listNone")
  })

  it('says the storage check has not run', async () => {
    const app = await open(makeOverview())

    app.root.querySelector<HTMLElement>('[data-storage-check]')!.click()

    await vi.waitFor(() => expect(readText(document.body.querySelector('[data-storage-check-panel]'))).toContain('Not run yet'))
  })
})

describe('the figures and the latest changes', () => {
  it('shows four figures, each a link', async () => {
    const app = await open(makeOverview())

    expect(readFigure(app, 'ai')).toBe('AI this month$7.65of $20 for the whole server')
    expect(readFigure(app, 'stored')).toBe('Stored8.2 GB6 households, 1 suspended')
    expect(readFigure(app, 'accounts')).toBe('Accounts111 admin, 1 disabled')
    expect(readFigure(app, 'sign-ups')).toBe('Sign-upsInvite only1 open invite')
    expect([...app.root.querySelectorAll('[data-figure] a')].map((a) => a.getAttribute('href'))).toEqual([
      '/admin/limits',
      '/admin/households?sort=storage',
      '/admin/accounts',
      '/admin/sign-ups',
    ])
  })

  it.each([
    [null, 'No limit for the whole server'],
    [0, 'AI is off for the whole server'],
  ])('says a server limit of %s in words with no bar', async (modelCeilingUsd, words) => {
    const app = await open(makeOverview({ modelCeilingUsd }))

    expect(readFigure(app, 'ai')).toContain(words)
    expect(app.root.querySelector('[data-figure="ai"] [data-meter]')).toBeNull()
  })

  it('shows the last four changes and See all', async () => {
    const app = await open(makeOverview())

    expect(app.root.querySelectorAll('[data-action]')).toHaveLength(4)
    const all = [...app.root.querySelectorAll('a')].find((a) => readText(a) === 'See all')!
    expect(all.getAttribute('href')).toBe('/admin/activity')
  })

  it('says so when the overview cannot be loaded', async () => {
    stubViewport(1280)
    const app = await mountRoutedApp(
      '/admin',
      {
        'GET /api/auth/me': () => Response.json({ ...cook, isInstanceAdmin: true }),
        'GET /api/auth/providers': () => Response.json({ google: false }),
        'GET /api/admin/overview': () => makeProblemResponse(500, 'server-error', 'Broken.'),
      },
      true,
    )
    apps.push(app)

    expect(readText(app.root)).toContain('Could not load the overview.')
  })
})
