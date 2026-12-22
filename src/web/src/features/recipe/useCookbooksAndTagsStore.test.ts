import 'fake-indexeddb/auto'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '@/api'
import { announceHouseholdChanged } from '@/features/household/householdChange'
import { clearOffline, writeOffline } from '@/features/offline/offlineStore'
import { useSessionStore } from '@/features/session/useSessionStore'
import { cook } from '@/test/authFakes'
import { household, householdId } from '@/test/recipeFakes'
import { announceRecipesChanged } from './recipesChange'
import { useCookbooksAndTagsStore } from './useCookbooksAndTagsStore'

const base = `/api/households/${householdId}`
type Answer = () => Response | Promise<Response>
let answers: Record<string, Answer>
let asked: string[]

const makeBook = (id: string, name: string, recipeCount: number) => ({ id, name, description: null, recipeCount })
const settled = () => new Promise((resolve) => setTimeout(resolve, 60))
const throwOfflineError = () => {
  throw new TypeError('Failed to fetch')
}

function open() {
  setActivePinia(createPinia())
  useSessionStore().account = cook
  return useCookbooksAndTagsStore()
}

beforeEach(async () => {
  asked = []
  answers = {
    'GET /api/households': () => Response.json([household]),
    [`GET ${base}/cookbooks`]: () => Response.json([makeBook('c1', 'Weeknights', 3)]),
    [`GET ${base}/recipes/tags`]: () => Response.json([{ label: 'dinner', count: 8 }]),
  }
  api.setConfig({
    baseUrl: 'http://localhost',
    fetch: (async (input: Request) => {
      const key = `${input.method} ${new URL(input.url).pathname}`
      asked.push(key)
      const answer = answers[key]
      if (!answer) throw new TypeError('Failed to fetch')
      return answer()
    }) as unknown as typeof fetch,
  })
  await clearOffline()
})

afterEach(() => vi.restoreAllMocks())

describe('the cookbooks and tags the side bar and the recipe list share', () => {
  it('reads nothing until the shell wants it, then reads both', async () => {
    const groups = open()
    await groups.refresh()
    expect(asked).toEqual([])

    groups.setReading(true)
    await vi.waitFor(() => expect(groups.loaded).toBe(true))

    expect(groups.cookbooks.map((c) => c.name)).toEqual(['Weeknights'])
    expect(groups.tags).toEqual([{ label: 'dinner', count: 8 }])
    groups.setReading(false)
  })

  it('keeps only the newest answer when an earlier read finishes last', async () => {
    let release: (response: Response) => void = () => {}
    answers[`GET ${base}/recipes/tags`] = () => new Promise<Response>((resolve) => (release = resolve))
    const groups = open()
    groups.setReading(true)
    await vi.waitFor(() => expect(asked).toContain(`GET ${base}/recipes/tags`))
    await settled()
    const first = release
    answers[`GET ${base}/recipes/tags`] = () => Response.json([{ label: 'newer', count: 1 }])

    await groups.refresh()
    first(Response.json([{ label: 'older', count: 9 }]))
    await settled()

    expect(groups.tags.map((t) => t.label)).toEqual(['newer'])
    groups.setReading(false)
  })

  it('reads again when a recipe, tag or cookbook is changed here and when the connection returns', async () => {
    const groups = open()
    groups.setReading(true)
    await vi.waitFor(() => expect(groups.loaded).toBe(true))
    const before = asked.filter((k) => k.endsWith('/cookbooks')).length
    answers[`GET ${base}/cookbooks`] = () => Response.json([makeBook('c1', 'Weeknights', 4)])

    announceRecipesChanged()
    await vi.waitFor(() => expect(groups.cookbooks[0]!.recipeCount).toBe(4))

    window.dispatchEvent(new Event('online'))
    await settled()
    expect(asked.filter((k) => k.endsWith('/cookbooks')).length).toBe(before + 2)
    groups.setReading(false)
  })

  it('drops what it holds when the household changes, and reads the new one', async () => {
    const groups = open()
    groups.setReading(true)
    await vi.waitFor(() => expect(groups.loaded).toBe(true))
    answers[`GET ${base}/cookbooks`] = () => Response.json([])
    answers[`GET ${base}/recipes/tags`] = () => new Promise<Response>(() => {})

    announceHouseholdChanged()

    expect(groups.cookbooks).toEqual([])
    expect(groups.tags).toEqual([])
    expect(groups.loaded).toBe(false)
    groups.setReading(false)
  })

  it('drops everything when the account signs out or changes, and when the shell stops wanting it', async () => {
    const groups = open()
    groups.setReading(true)
    await vi.waitFor(() => expect(groups.tags).toHaveLength(1))

    useSessionStore().account = null
    await settled()
    expect(groups.tags).toEqual([])
    expect(groups.cookbooks).toEqual([])

    useSessionStore().account = cook
    await vi.waitFor(() => expect(groups.tags).toHaveLength(1))
    groups.setReading(false)
    expect(groups.tags).toEqual([])
    const count = asked.length
    announceRecipesChanged()
    await settled()
    expect(asked.length).toBe(count)
  })

  it('says the cookbooks need a connection and counts tags from the saved recipes when the server cannot be reached', async () => {
    await writeOffline(`recipes:${householdId}`, [
      { id: 'a', title: 'A', createdAt: '2026-12-01T00:00:00Z', tags: ['dinner', 'quick'] },
      { id: 'b', title: 'B', createdAt: '2026-12-02T00:00:00Z', tags: ['dinner'] },
    ])
    await writeOffline('household', householdId)
    answers = { 'GET /api/households': throwOfflineError, [`GET ${base}/cookbooks`]: throwOfflineError, [`GET ${base}/recipes/tags`]: throwOfflineError }
    const groups = open()

    groups.setReading(true)
    await vi.waitFor(() => expect(groups.loaded).toBe(true))

    expect(groups.cookbooksOffline).toBe(true)
    expect(groups.tags).toEqual([
      { label: 'dinner', count: 2 },
      { label: 'quick', count: 1 },
    ])
    groups.setReading(false)
  })
})
