import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ImportDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'

const imports = `/api/households/${householdId}/imports`
const parentId = '44444444-0000-4000-8000-000000000001'
const childId = '44444444-0000-4000-8000-000000000002'
const base = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
}

const makeImport = (over: Partial<ImportDetail> = {}): ImportDetail => ({
  id: parentId,
  url: null,
  state: 'NeedsChoice',
  startedBy: cook.id,
  startedAt: '2026-12-09T10:00:00Z',
  failure: null,
  snapshot: null,
  draft: null,
  duplicates: [],
  kind: 'File',
  fileName: 'cookbook.pdf',
  ...over,
})

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, () => Response>
const mounted: App[] = []

async function open(path: string, answers: Answers = {}) {
  const app = await mountRoutedApp(path, { ...base, ...answers })
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('h1')?.textContent).not.toMatch(/^(Opening the import|Loading)/))
  await app.settle()
  return app
}

beforeEach(async () => {
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
})

describe('an import that came from a choice, or was discarded', () => {
  it('says so on the screen of an import that was discarded', async () => {
    const app = await open(`/recipes/import/${parentId}`, {
      [`GET ${imports}/${parentId}`]: () => Response.json(makeImport({ state: 'Discarded' })),
    })

    expect(app.root.querySelector('[data-discarded]')!.textContent).toContain('discarded')
  })

  it('offers a way back to the document from a chosen recipe that failed', async () => {
    const app = await open(`/recipes/import/${childId}`, {
      [`GET ${imports}/${childId}`]: () =>
        Response.json(makeImport({ id: childId, state: 'Failed', parentId, failure: { code: 'NothingReadable', message: 'No recipe could be found.' } })),
    })

    expect(app.root.textContent).toContain('This import did not work')
    expect(app.root.querySelector('[data-back-to-choice]')!.getAttribute('href')).toBe(`/recipes/import/${parentId}`)
  })
})
