import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import type { AdminActionEntry, AdminActionList } from '@/api'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

const apps: { unmount(): void }[] = []

const ana = 'aaaaaaaa-0000-4000-8000-000000000001'
const cy = 'aaaaaaaa-0000-4000-8000-000000000003'
const ben = 'bbbbbbbb-0000-4000-8000-000000000002'

const makeEntry = (id: string, admin: string, email: string, action: AdminActionEntry['action'], target: string, name: string, at: string): AdminActionEntry => ({
  id,
  adminAccountId: admin,
  adminEmail: email,
  action,
  targetKind: 'account',
  targetId: target,
  targetName: name,
  details: null,
  at,
})

const byAna = makeEntry('e1', ana, 'ana@example.test', 'admin-revoked', ben, 'ben@example.test', '2026-12-19T12:05:00Z')
const byCy = makeEntry('e2', cy, 'cy@example.test', 'admin-granted', ben, 'ben@example.test', '2026-12-19T12:00:00Z')

const makeList = (entries: AdminActionEntry[]): AdminActionList => ({ entries, total: entries.length, page: 1, pageSize: 50 })

const open = async (path: string, activity: (request: Request) => Response) => {
  const app = await mountRoutedApp(
    path,
    {
      'GET /api/auth/me': () => Response.json({ ...cook, isInstanceAdmin: true }),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/admin/activity': activity,
    },
    true,
  )
  apps.push(app)
  return app
}

const findAskedRequests = (app: Awaited<ReturnType<typeof open>>) =>
  app.requests.filter((r) => new URL(r.url).pathname === '/api/admin/activity').map((r) => new URL(r.url).searchParams.toString())

const answerFilteredList = (request: Request) => {
  const query = new URL(request.url).searchParams
  return Response.json(makeList([byAna, byCy].filter((e) => (!query.get('admin') || e.adminAccountId === query.get('admin')) && (!query.get('target') || e.targetId === query.get('target')))))
}

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
})
afterEach(() => apps.splice(0).forEach((app) => app.unmount()))

describe('the Activity page', () => {
  it('shows the amount beside a budget action and nothing beside one with no details', async () => {
    const set: AdminActionEntry = { ...byAna, id: 'e3', action: 'household-budget-set', targetKind: 'household', targetName: 'Alder', details: '$3.00' }
    const cleared: AdminActionEntry = { ...byCy, id: 'e4', action: 'household-budget-cleared', targetKind: 'household', targetName: 'Alder', details: null }
    const app = await open('/admin/activity', () => Response.json(makeList([set, cleared])))

    const actions = [...app.root.querySelectorAll('tbody tr')].map((row) => readText(row.querySelectorAll('td')[2]))
    expect(actions).toEqual(['Set a household budget ($3.00)', 'Cleared a household budget'])
  })

  it('is in the admin navigation after Accounts and lists When, Admin, Action and Target', async () => {
    const app = await open('/admin/activity', answerFilteredList)

    const links = [...app.root.querySelectorAll('nav[aria-label="Admin"] a')].map((a) => readText(a))
    expect(links).toEqual(['Overview', 'Accounts', 'Households', 'Sign-ups', 'Settings', 'Activity'])
    expect([...app.root.querySelectorAll('th')].map((th) => readText(th))).toEqual(['When', 'Admin', 'Action', 'Target'])
    const rows = [...app.root.querySelectorAll('tbody tr')]
    expect(rows.map((row) => [...row.querySelectorAll('td')].slice(1).map((td) => readText(td)))).toEqual([
      ['ana@example.test', 'Revoked admin', 'ben@example.test'],
      ['cy@example.test', 'Granted admin', 'ben@example.test'],
    ])
  })

  it('filters by an admin when their email is clicked, shows a chip, and removing the chip lists everyone again', async () => {
    const app = await open('/admin/activity', answerFilteredList)

    app.root.querySelector<HTMLElement>('tbody tr a')!.click()
    await app.settle()

    expect(app.where().query).toEqual({ admin: ana })
    expect(findAskedRequests(app).at(-1)).toBe(`admin=${ana}&page=1`)
    expect(app.root.querySelectorAll('tbody tr')).toHaveLength(1)
    const chips = app.root.querySelector('ul[aria-label="Filters"]')!
    expect(readText(chips)).toBe('Admin: ana@example.test')

    chips.querySelector<HTMLElement>('[aria-label="Remove admin filter"]')!.click()
    await app.settle()

    expect(app.where().query).toEqual({})
    expect(app.root.querySelectorAll('tbody tr')).toHaveLength(2)
    expect(app.root.querySelector('ul[aria-label="Filters"]')).toBeNull()
  })

  it('filters by a target when its name is clicked and keeps both filters together', async () => {
    const app = await open(`/admin/activity?admin=${cy}`, answerFilteredList)

    app.root.querySelector<HTMLElement>('tbody td:last-child a')!.click()
    await app.settle()

    expect(app.where().query).toEqual({ admin: cy, target: ben })
    const chips = readText(app.root.querySelector('ul[aria-label="Filters"]'))
    expect(chips).toContain('Admin: cy@example.test')
    expect(chips).toContain('Target: ben@example.test')
  })

  it('says there are no admin actions yet, and that none match when filtered', async () => {
    const empty = await open('/admin/activity', () => Response.json(makeList([])))
    expect(readText(empty.root)).toContain('No admin actions yet.')
    const filtered = await open(`/admin/activity?target=${ana}`, () => Response.json(makeList([])))
    expect(readText(filtered.root)).toContain('No admin actions match.')
  })
})
