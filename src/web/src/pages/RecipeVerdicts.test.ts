import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { CookLogEntryChanges, RecipeListItem } from '@/api'
import { clearOffline, getOfflineEpoch, readOffline, writeOffline } from '@/features/offline/offlineStore'
import { keepMadeRecipe } from '@/features/recipe/recipeSource'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const sam = 'aaaaaaaa-0000-4000-8000-000000000001'
const entry = { id: 'e1', recipeId: soupId, cookedOn: '2026-12-15', scale: { numerator: 1, denominator: 1 }, note: null, verdicts: [], recordedAt: '2026-12-15T20:00:00Z' }
let listed: RecipeListItem
let sent: CookLogEntryChanges[]

const answers = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes`]: () => Response.json([listed]),
  [`GET ${base}/recipes/${soupId}`]: () => Response.json(soup),
  [`GET ${base}/recipes/${soupId}/cook-log`]: () => Response.json([entry]),
  [`GET ${base}/eaters`]: () => Response.json([{ id: sam, name: 'Sam', isMember: true, dietaryFlags: [], foodExclusions: [] }]),
  [`PUT ${base}/recipes/${soupId}/cook-log/e1`]: async (request: Request) => {
    const body = (await request.json()) as CookLogEntryChanges
    sent.push(body)
    listed = { ...listed, verdicts: [{ eaterId: sam, eaterName: 'Sam', verdict: 'Loved', cookedOn: entry.cookedOn }] }
    return Response.json({ ...entry, ...body })
  },
}

async function open() {
  const app = await mountRoutedApp('/recipes', answers, true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-list]')).not.toBeNull())
  return app
}
const verdicts = (root: HTMLElement) => [...root.querySelectorAll('[data-verdicts] li')].map((item) => item.textContent?.replace(/\s+/g, ' ').trim())

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 16, 10, 0))
  localStorage.clear()
  await clearOffline()
  stubViewport(1280)
  sent = []
  listed = { id: soupId, title: 'Lentil soup', createdAt: '2026-12-01T00:00:00Z', tags: [], lastCookedOn: '2026-12-15' }
})

afterEach(() => {
  vi.useRealTimers()
  vi.unstubAllGlobals()
})

describe('How was it? on a card', () => {
  it('opens that cook in the panel, and after Save the card shows the verdicts', async () => {
    const app = await open()

    app.root.querySelector<HTMLButtonElement>('[data-how-was-it]')!.click()

    await vi.waitFor(() => expect(document.body.querySelector('[data-verdict-eater] select')).not.toBeNull())
    expect(document.body.querySelector('[role="dialog"]')!.textContent).toContain('How was it?')
    expect(document.body.querySelector<HTMLInputElement>('input[name="cooked-on"]')!.value).toBe('2026-12-15')
    const select = document.body.querySelector<HTMLSelectElement>('[data-verdict-eater] select')!
    select.value = 'Loved'
    select.dispatchEvent(new Event('change', { bubbles: true }))
    document.body.querySelector<HTMLButtonElement>('[data-cook-log-save]')!.click()

    await vi.waitFor(() => expect(verdicts(app.root)).toEqual(['SSam loved it']))
    expect(sent[0]!.verdicts).toEqual([{ eaterId: sam, verdict: 'Loved' }])
    expect(app.root.querySelector('[data-how-was-it]')).toBeNull()
  })

  it('is not asked of a cook 8 days old, which shows the older verdicts', async () => {
    listed = { ...listed, lastCookedOn: '2026-12-08', verdicts: [{ eaterId: sam, eaterName: 'Sam', verdict: 'Tolerated', cookedOn: '2026-11-01' }] }
    const app = await open()

    expect(app.root.querySelector('[data-how-was-it]')).toBeNull()
    expect(verdicts(app.root)).toEqual(['SSam tolerated it'])
  })

  it('is hidden without a connection', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await open()

    expect(app.root.querySelector('[data-how-was-it]')).toBeNull()
  })
})

describe('the list kept on the device', () => {
  it('keeps the verdicts and cookbooks of a recipe that is saved again', async () => {
    const app = await open()
    await app.settle()
    const kept = { verdicts: [{ eaterId: sam, eaterName: 'Sam', verdict: 'Liked' as const, cookedOn: '2026-12-01' }], cookbookIds: ['b1'] }
    await writeOffline(`recipes:${householdId}`, [{ ...listed, ...kept }])

    await keepMadeRecipe({ ...soup, title: 'Better soup' }, getOfflineEpoch())

    expect(await readOffline(`recipes:${householdId}`)).toMatchObject([{ title: 'Better soup', ...kept }])
  })
})
