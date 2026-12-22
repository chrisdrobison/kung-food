import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeListItem } from '@/api'
import { clearOffline, readOffline, writeOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const recipes = `/api/households/${householdId}/recipes`
const makeItem = (id: string, title: string, tags: string[]): RecipeListItem => ({ id, title, createdAt: '2026-12-01T00:00:00Z', tags })

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, (request: Request) => Response | Promise<Response>>
const mounted: App[] = []

let stored: RecipeListItem[]
let sent: unknown[]

const countTags = () => {
  const counts = new Map<string, number>()
  for (const r of stored) for (const t of r.tags ?? []) counts.set(t, (counts.get(t) ?? 0) + 1)
  return [...counts].map(([label, count]) => ({ label, count }))
}

const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${recipes}`]: () => Response.json(stored),
  [`GET ${recipes}/tags`]: () => Response.json(countTags()),
  [`POST ${recipes}/tags/rename`]: async (request) => {
    const body = (await request.json()) as { from: string; to: string }
    sent.push(body)
    stored = stored.map((r) => ({ ...r, tags: [...new Set((r.tags ?? []).map((t) => (t === body.from ? body.to : t)))] }))
    return Response.json({ label: body.to, count: stored.filter((r) => r.tags?.includes(body.to)).length })
  },
  ...extra,
})

/** Finds the body, where the Filter sheet opens. */
const sheet = () => document.body
async function open(path: string, extra: Answers = {}, withSheet = true) {
  const app = await mountRoutedApp(path, buildAnswerRoutes(extra), true)
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('[data-filter-open]')).not.toBeNull())
  await app.settle()
  if (withSheet) {
    app.root.querySelector<HTMLButtonElement>('[data-filter-open]')!.click()
    await vi.waitFor(() => expect(sheet().querySelector('[data-tag-filter]')).not.toBeNull())
  }
  return app
}

const toggles = () => [...sheet().querySelectorAll('[data-tag-toggle]')].map((b) => b.getAttribute('aria-label'))
const sideTags = (app: App) => [...app.root.querySelectorAll('[data-side-group="tags"] [data-side-entry]')].map((a) => a.getAttribute('aria-label'))
const notice = () => sheet().querySelector('[data-tag-rename-notice]')!.textContent!.trim()
const newName = () => sheet().querySelector<HTMLInputElement>('[data-tag-rename-name] input')!

async function rename(app: App, from: string, to: string) {
  sheet().querySelector<HTMLButtonElement>('[data-tag-rename-open]')!.click()
  await vi.waitFor(() => expect(sheet().querySelector('[data-tag-rename] select')).not.toBeNull())
  const select = sheet().querySelector<HTMLSelectElement>('[data-tag-rename] select')!
  select.value = from
  select.dispatchEvent(new Event('change', { bubbles: true }))
  app.type(newName(), to)
  sheet().querySelector<HTMLButtonElement>('[data-tag-rename-save]')!.click()
  await app.settle()
}

beforeEach(async () => {
  stubViewport(1360)
  await clearOffline()
  sent = []
  stored = [makeItem('a', 'Lentil soup', ['Weeknight', 'Vegetarian']), makeItem('b', 'Barley stew', ['Weeknight']), makeItem('c', 'Pancakes', [])]
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('renaming a tag from the recipe list', () => {
  it('sends the old and new name, then shows the new tag on its recipes and in the filter', async () => {
    const app = await open('/recipes')
    await rename(app, 'Weeknight', 'Dinner')
    await vi.waitFor(() => expect(notice()).toBe('Renamed Weeknight to Dinner.'))
    expect(sent).toEqual([{ from: 'Weeknight', to: 'Dinner' }])
    await vi.waitFor(() => expect(toggles()).toEqual(['Dinner (2)', 'Vegetarian (1)']))
    await vi.waitFor(() => expect(sideTags(app)).toEqual(['Dinner, 2 recipes', 'Vegetarian, 1 recipe']))
    expect(sheet().querySelector('[data-tag-rename-name]')).toBeNull()
  })

  it('follows a chosen filter to the new name in the address', async () => {
    const app = await open('/recipes?tag=Weeknight')
    await rename(app, 'Weeknight', 'Dinner')
    await vi.waitFor(() => expect([app.where().query.tag].flat()).toEqual(['Dinner']))
  })

  it('keeps the list and the recipes saved on this device in step', async () => {
    await writeOffline(`recipes:${householdId}`, stored)
    await writeOffline(`recipe:${householdId}:a`, { id: 'a', title: 'Lentil soup', tags: ['Weeknight'] })
    const app = await open('/recipes')
    await rename(app, 'Weeknight', 'Dinner')
    await vi.waitFor(() => expect(sent).toHaveLength(1))
    await vi.waitFor(async () => expect((await readOffline<{ tags: string[] }>(`recipe:${householdId}:a`))!.tags).toEqual(['Dinner']))
    expect((await readOffline<RecipeListItem[]>(`recipes:${householdId}`))!.map((r) => r.tags)).toEqual([['Dinner', 'Vegetarian'], ['Dinner'], []])
  })

  it('refuses a blank name in words without asking the server', async () => {
    const app = await open('/recipes')
    await rename(app, 'Weeknight', '  ')
    expect(sheet().querySelector('[data-tag-rename]')!.textContent).toContain('Give the tag a name.')
    expect(sent).toEqual([])
  })

  it('shows the server refusal beside the field and keeps the form', async () => {
    const refusal = Response.json(
      { type: 'urn:kungfood:problem:no-such-tag', title: 'x', status: 404, detail: 'No recipe in this household has that tag.' },
      { status: 404, headers: { 'Content-Type': 'application/problem+json' } },
    )
    const app = await open('/recipes', { [`POST ${recipes}/tags/rename`]: () => refusal.clone() })
    await rename(app, 'Weeknight', 'Dinner')
    expect(sheet().querySelector('[data-tag-rename]')!.textContent).toContain('No recipe in this household has that tag.')
    expect(sheet().querySelector('[data-tag-rename-save]')).not.toBeNull()
  })

  it('is off without a connection, and says so', async () => {
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false)
    await open('/recipes')
    expect(sheet().querySelector<HTMLButtonElement>('[data-tag-rename-open]')!.disabled).toBe(true)
    expect(sheet().querySelector('[data-tag-rename-offline]')!.textContent).toBe('Renaming a tag needs a connection.')
  })

  it('is not offered when the household has no tags', async () => {
    stored = [makeItem('c', 'Pancakes', [])]
    const app = await open('/recipes', {}, false)
    app.root.querySelector<HTMLButtonElement>('[data-filter-open]')!.click()
    await vi.waitFor(() => expect(sheet().querySelector('[role="dialog"]')).not.toBeNull())
    expect(sheet().querySelector('[data-tag-rename]')).toBeNull()
  })

  it('closes the form on Escape and leaves the sheet open', async () => {
    const app = await open('/recipes')
    sheet().querySelector<HTMLButtonElement>('[data-tag-rename-open]')!.click()
    await vi.waitFor(() => expect(newName()).not.toBeNull())

    newName().dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, cancelable: true }))
    await app.settle()

    expect(sheet().querySelector('[data-tag-rename-name]')).toBeNull()
    expect(sheet().querySelector('[role="dialog"]')).not.toBeNull()
    expect(document.activeElement).toBe(sheet().querySelector('[data-tag-rename-open]'))
  })
})
