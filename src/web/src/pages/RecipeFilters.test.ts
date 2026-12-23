import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeListItem } from '@/api'
import { clearOffline, writeOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const robin = 'aaaaaaaa-0000-4000-8000-000000000001'
const weeknights = 'bbbbbbbb-0000-4000-8000-000000000001'
const baking = 'bbbbbbbb-0000-4000-8000-000000000002'
const liked = [{ eaterId: robin, eaterName: 'Robin', verdict: 'Liked' as const, cookedOn: '2026-11-01' }]
const makeItem = (id: string, title: string, over: Partial<RecipeListItem> = {}): RecipeListItem => ({ id, title, createdAt: '2026-12-01T00:00:00Z', tags: [], ...over })
const list = [
  makeItem('a', 'Curry', { tags: ['Spicy'], totalMinutes: 30, cookbookIds: [weeknights], verdicts: liked, lastCookedOn: '2026-11-01' }),
  makeItem('b', 'Dal', { tags: ['Spicy'], totalMinutes: 25, cookbookIds: [weeknights] }),
  makeItem('c', 'Cake', { tags: ['Sweet'], totalMinutes: 60, cookbookIds: [baking] }),
]
const books = [
  { id: weeknights, name: 'Weeknights', recipeCount: 2 },
  { id: baking, name: 'Baking', recipeCount: 1 },
]
const everyFilter = `liked=${robin}&time=30&make=now&cooked=never&cookbook=${weeknights}&tag=Spicy&sort=pantry`
const answers = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes`]: (request: Request) => Response.json(new URL(request.url).searchParams.has('q') ? [list[2], list[1], list[0]] : list),
  [`GET ${base}/recipes/tags`]: () => Response.json([{ label: 'Spicy', count: 2 }, { label: 'Sweet', count: 1 }]),
  [`GET ${base}/cookbooks`]: () => Response.json(books),
  [`GET ${base}/pantry/recipes`]: () => Response.json({ stocked: true, recipes: list.map((recipe) => ({ recipeId: recipe.id, missing: [], substituted: [], unrecognised: 0, useSoon: [] })) }),
}

async function open(path: string) {
  const app = await mountRoutedApp(path, answers, true)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipes'))
  return app
}
const titles = (root: HTMLElement) => [...root.querySelectorAll('[data-recipe-title]')].map((title) => title.textContent)
const status = (root: HTMLElement) => root.querySelector('[data-search-status]')!.textContent!.trim()
const chips = (root: HTMLElement) => [...root.querySelectorAll<HTMLButtonElement>('[data-chip-row] button')]
const chipNames = (root: HTMLElement) => chips(root).map((chip) => chip.textContent?.trim())
const findChip = (root: HTMLElement, name: string) => chips(root).find((chip) => chip.textContent?.trim() === name)!
const toggles = (kind: string) => [...document.body.querySelectorAll<HTMLButtonElement>(`[data-${kind}-toggle]`)]
const readToggles = (kind: string) => toggles(kind).map((toggle) => `${toggle.getAttribute('aria-label')}${toggle.disabled ? ' off' : ''}`)
async function openPanel(root: HTMLElement) {
  root.querySelector<HTMLButtonElement>('[data-filter-open]')!.click()
  await vi.waitFor(() => expect(document.body.querySelector('[data-time-filter]')).not.toBeNull())
}

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  stubViewport(1280)
})

afterEach(() => vi.unstubAllGlobals())

describe('the Filters panel', () => {
  it('counts each cookbook in place of the chosen one and each tag on top, greying what would show none', async () => {
    const app = await open(`/recipes?cookbook=${weeknights}`)
    await openPanel(app.root)

    await vi.waitFor(() => expect(readToggles('cookbook')).toEqual(['Weeknights (2)', 'Baking (1)']))
    expect(readToggles('tag')).toEqual(['Spicy (2)', 'Sweet (0) off'])
    expect(document.body.querySelector('[role="dialog"]')!.textContent).toContain('2 of 3 recipes')
  })

  it('lets a chosen tag that shows none be turned off', async () => {
    const app = await open('/recipes?tag=Sweet&time=30')
    await openPanel(app.root)

    await vi.waitFor(() => expect(readToggles('tag')).toContain('Sweet (0)'))
    toggles('tag').find((toggle) => toggle.getAttribute('aria-label') === 'Sweet (0)')!.click()

    await vi.waitFor(() => expect(app.where().query.tag).toBeUndefined())
  })

  it('shows every filter of the address as on, and Clear all takes them all out', async () => {
    const app = await open(`/recipes?${everyFilter}`)
    await openPanel(app.root)

    await vi.waitFor(() =>
      expect(chipNames(app.root)).toEqual(['Can make now', '30 min or less', 'Spicy', 'Never cooked', 'Liked by Robin', 'Weeknights', 'Fewest to buy']),
    )
    expect(toggles('liked')[0]!.getAttribute('aria-pressed')).toBe('true')
    expect(document.body.querySelectorAll('[role="checkbox"][aria-checked="true"]')).toHaveLength(2)

    document.body.querySelector<HTMLButtonElement>('[data-filter-clear]')!.click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
    expect(titles(app.root)).toEqual(['Curry', 'Dal', 'Cake'])
  })

  it('stands for the quick filters while it is open, leaving only the chips that are on', async () => {
    const app = await open('/recipes?time=60')
    await vi.waitFor(() => expect(chipNames(app.root)).toEqual(['All 3', 'Can make now', '30 min or less', 'Spicy', 'Never cooked', '1 hr or less']))

    await openPanel(app.root)

    expect(chipNames(app.root)).toEqual(['1 hr or less'])
  })
})

describe('a search with filters', () => {
  it('keeps the order of the search and shows only what passes', async () => {
    const app = await open('/recipes?q=a&tag=Spicy')

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Dal', 'Curry']))
    expect(status(app.root)).toBe('2 recipes match "a".')
  })

  it('says when the filters leave nothing of it, and Clear takes off both', async () => {
    const app = await open('/recipes?q=a&tag=nothing')

    await vi.waitFor(() => expect(status(app.root)).toBe('No recipes match "a" with these filters.'))
    app.root.querySelector<HTMLButtonElement>('[data-clear-filters]')!.click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe('/recipes'))
  })
})

describe('the filters without a connection', () => {
  const fail = () => {
    throw new TypeError('Failed to fetch')
  }

  it('work on the saved recipes, and the pantry and the cookbooks say they need a connection', async () => {
    const first = await open('/recipes')
    await first.settle()
    first.stop()
    first.root.remove()
    await writeOffline(`recipes:${householdId}`, list)
    localStorage.setItem('kf-signed-in', '1')
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    const app = await mountRoutedApp(`/recipes?liked=${robin}&time=30&tag=Spicy`, Object.fromEntries(Object.keys(answers).map((key) => [key, fail])), true)

    await vi.waitFor(() => expect(titles(app.root)).toEqual(['Curry']))
    await openPanel(app.root)
    expect(document.body.querySelector('[data-pantry-reason]')!.textContent).toContain('The pantry needs a connection.')
    await vi.waitFor(() => expect(document.body.querySelector('[data-cookbook-offline]')?.textContent).toBe('Cookbooks need a connection.'))
  })
})

describe('a chip that goes away when it is pressed', () => {
  beforeEach(() => stubViewport(390))

  it('leaves the focus on the next chip, or on Filters after the last', async () => {
    const app = await open('/recipes?time=30&cooked=never')
    await vi.waitFor(() => expect(chipNames(app.root)).toEqual(['30 min or less', 'Never cooked']))

    findChip(app.root, '30 min or less').click()
    await vi.waitFor(() => expect(document.activeElement).toBe(findChip(app.root, 'Never cooked')))

    findChip(app.root, 'Never cooked').click()
    await vi.waitFor(() => expect(document.activeElement).toBe(app.root.querySelector('[data-filter-open]')))
  })
})
