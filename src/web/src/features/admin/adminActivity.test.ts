import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AdminActionEntry, AdminActionKind, AdminActionList } from '@/api'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'
import { buildSentence } from './adminActivityText'

const apps: { unmount(): void }[] = []

const sam = 'aaaaaaaa-0000-4000-8000-000000000001'
const cy = 'aaaaaaaa-0000-4000-8000-000000000003'
const lee = 'bbbbbbbb-0000-4000-8000-000000000002'

const makeEntry = (changes: Partial<AdminActionEntry> = {}): AdminActionEntry => ({
  id: 'e1',
  adminAccountId: sam,
  adminEmail: 'sam@example.test',
  adminName: 'Sam',
  action: 'account-disabled',
  targetKind: 'account',
  targetId: lee,
  targetName: 'Lee',
  details: null,
  at: '2026-12-14T12:00:00Z',
  ...changes,
})

const read = (entry: AdminActionEntry) => {
  const { before, target, after } = buildSentence(entry)
  return [before, target, after].filter(Boolean).join(' ')
}

describe('the sentence of each action', () => {
  const household = { targetKind: 'household', targetName: 'Alder' } as const
  const server = { targetKind: 'server', targetName: 'Sign-ups' } as const
  const cases: Record<AdminActionKind, [Partial<AdminActionEntry>, string][]> = {
    'admin-granted': [[{}, 'made Lee an admin']],
    'admin-revoked': [[{}, 'removed admin from Lee']],
    'account-disabled': [[{}, 'disabled the account of Lee']],
    'account-enabled': [[{}, 'enabled the account of Lee']],
    'sign-ups-closed': [[server, 'made sign-ups invite only on this server']],
    'sign-ups-opened': [[server, 'opened sign-ups to anyone on this server']],
    'sign-up-invite-made': [
      [{ targetKind: 'sign-up-invite', targetName: 'marta@example.test' }, 'made a sign-up invite for marta@example.test'],
      [{ targetKind: 'sign-up-invite', targetName: 'Anyone' }, 'made a sign-up invite for anyone'],
    ],
    'sign-up-invite-revoked': [
      [{ targetKind: 'sign-up-invite', targetName: 'marta@example.test' }, 'cancelled the sign-up invite for marta@example.test'],
      [{ targetKind: 'sign-up-invite', targetName: 'Anyone' }, 'cancelled the sign-up invite for anyone'],
    ],
    'household-budget-set': [[{ ...household, details: '$10.00' }, 'set the AI limit to $10 for Alder']],
    'household-budget-cleared': [[household, 'set the AI limit to the default for Alder']],
    'model-budget-default-set': [[{ ...server, details: '$5.00' }, 'set the AI limit per household to $5 on this server']],
    'model-ceiling-set': [[{ ...server, details: '$20.50' }, 'set the AI limit for everyone to $20.50 on this server']],
    'model-ceiling-cleared': [[server, 'removed the AI limit for everyone on this server']],
    'storage-quota-default-set': [
      [{ ...server, details: '512 MB' }, 'set the storage per household to 512 MB on this server'],
      [{ ...server, details: 'No limit' }, 'removed the storage limit per household on this server'],
    ],
    'household-storage-quota-set': [
      [{ ...household, details: '512 MB' }, 'set the storage to 512 MB for Alder'],
      [{ ...household, details: 'No limit' }, 'removed the storage limit for Alder'],
    ],
    'household-storage-quota-cleared': [[household, 'set the storage to the default for Alder']],
    'household-suspended': [[household, 'suspended Alder']],
    'household-resumed': [[household, 'resumed Alder']],
    'household-deleted': [[household, 'deleted the household Alder']],
    'account-deleted': [
      [{}, 'deleted the account of Lee'],
      [{ targetId: sam, targetName: 'sam@example.test' }, 'deleted their own account sam@example.test'],
    ],
  }

  it.each(Object.entries(cases))('words %s', (action, examples) => {
    for (const [changes, words] of examples) expect(read(makeEntry({ ...changes, action: action as AdminActionKind }))).toBe(words)
  })
})

async function open(path: string, activity: (request: Request) => Response) {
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

type Mounted = Awaited<ReturnType<typeof open>>

const makeList = (entries: AdminActionEntry[]): AdminActionList => ({ entries, total: entries.length, page: 1, pageSize: 50 })
const bySam = makeEntry()
const byGone = makeEntry({ id: 'e2', adminAccountId: cy, adminEmail: 'cy@example.test', adminName: null, action: 'admin-granted' })
const answerFiltered = (request: Request) => {
  const query = new URL(request.url).searchParams
  return Response.json(
    makeList([bySam, byGone].filter((e) => (!query.get('admin') || e.adminAccountId === query.get('admin')) && (!query.get('target') || e.targetId === query.get('target')))),
  )
}
const findSentences = (app: Mounted) => [...app.root.querySelectorAll('[data-sentence]')].map((p) => readText(p))

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date('2026-12-24T18:00:00Z'))
  localStorage.clear()
  stubViewport(1280)
})
afterEach(() => {
  apps.splice(0).forEach((app) => app.unmount())
  vi.useRealTimers()
})

describe('the Activity page', () => {
  it('names an admin by display name, and by email once their account is gone', async () => {
    const app = await open('/admin/activity', answerFiltered)

    expect(findSentences(app)).toEqual(['Sam disabled the account of Lee', 'cy@example.test made Lee an admin'])
  })

  it('names two admins who share a name by email', async () => {
    const app = await open('/admin/activity', () => Response.json(makeList([bySam, makeEntry({ id: 'e3', adminAccountId: cy, adminEmail: 'sam2@example.test' })])))

    expect(findSentences(app)[0]).toContain('sam@example.test')
    expect(findSentences(app)[1]).toContain('sam2@example.test')
  })

  it('shows the time, with the year only when it is not this one, and how much a deletion removed', async () => {
    const app = await open('/admin/activity', () =>
      Response.json(
        makeList([
          makeEntry({ action: 'household-deleted', targetKind: 'household', targetName: 'Pine', details: '2 members, 10 bytes freed' }),
          makeEntry({ id: 'e2', at: '2025-12-14T12:00:00Z' }),
        ]),
      ),
    )

    const times = [...app.root.querySelectorAll('time')].map((t) => readText(t))
    expect(times[0]).toMatch(/^14 December, \d{2}:00$/)
    expect(times[1]).toMatch(/^14 December 2025, \d{2}:00$/)
    expect(findSentences(app)[0]).toBe('Sam deleted the household Pine (2 members, 10 bytes freed)')
  })

  it('filters by an admin, shows a chip with who it is, and removing the chip lists everyone again', async () => {
    const app = await open('/admin/activity', answerFiltered)

    app.root.querySelector<HTMLElement>('[data-sentence] a')!.click()
    await app.settle()

    expect(app.where().query).toEqual({ admin: sam })
    const chips = app.root.querySelector('ul[aria-label="Filters"]')!
    expect(readText(chips)).toBe('Admin: Sam')

    chips.querySelector<HTMLElement>('[aria-label="Remove admin filter"]')!.click()
    await app.settle()

    expect(app.where().query).toEqual({})
    expect(findSentences(app)).toHaveLength(2)
  })

  it('filters by a target and keeps both filters together', async () => {
    const app = await open(`/admin/activity?admin=${cy}`, answerFiltered)

    ;[...app.root.querySelectorAll<HTMLElement>('[data-sentence] a')].at(-1)!.click()
    await app.settle()

    expect(app.where().query).toEqual({ admin: cy, target: lee })
    const chips = readText(app.root.querySelector('ul[aria-label="Filters"]'))
    expect(chips).toContain('Admin: cy@example.test')
    expect(chips).toContain('Target: Lee')
  })

  it('says there are no admin actions yet, and that none match when filtered', async () => {
    const empty = await open('/admin/activity', () => Response.json(makeList([])))
    expect(readText(empty.root)).toContain('No admin actions yet.')
    const filtered = await open(`/admin/activity?target=${sam}`, () => Response.json(makeList([])))
    expect(readText(filtered.root)).toContain('No admin actions match.')
  })
})
