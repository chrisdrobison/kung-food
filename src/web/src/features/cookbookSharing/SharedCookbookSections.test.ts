import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, menuButton } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const bakeId = '44444444-0000-4000-8000-000000000001'
const breadId = '55555555-0000-4000-8000-000000000001'
const bookPath = `${base}/shared-cookbooks/${bakeId}`
const recipePath = `${bookPath}/recipes/${soupId}`
const soupsId = '66666666-0000-4000-8000-000000000001'
const emptyId = '66666666-0000-4000-8000-000000000002'

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, (request: Request) => Response | Promise<Response>>

const item = (id: string, title: string) => ({ id, title, createdAt: '2026-12-01T10:00:00Z', tags: [] as string[] })

let role: 'Viewer' | 'Commenter' | 'Editor'
let sections: { id: string; name: string; recipeIds: string[] }[]
let apps: App[]

const shared = (): RecipeDetail => ({ ...soup, tags: undefined })

const answers = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/cookbooks`]: () => Response.json([]),
  [`GET ${base}/shared-cookbooks`]: () => Response.json([]),
  [`GET ${bookPath}`]: () =>
    Response.json({ id: bakeId, name: 'Sunday lunches', householdName: "Casey Cook's household", role, recipes: [item(soupId, 'Lentil soup'), item(breadId, 'Soda bread')], sections }),
  [`GET ${recipePath}`]: () => Response.json(shared()),
  ...extra,
})

async function open(path: string, extra: Answers = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(path, answers(extra), true)
  apps.push(app)
  return app
}

const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const asked = (app: App, method: string, path: string) => app.requests.filter((r) => r.method === method && new URL(r.url).pathname === path)

beforeEach(async () => {
  role = 'Editor'
  apps = []
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  for (const app of apps) {
    app.stop()
    app.unmount()
  }
  vi.restoreAllMocks()
  document.body.innerHTML = ''
})


beforeEach(() => {
  sections = [
    { id: soupsId, name: 'Soups', recipeIds: [soupId] },
    { id: emptyId, name: 'Bakes', recipeIds: [] },
  ]
})

const headings = (app: App) => [...app.root.querySelectorAll('[data-section-heading]')].map((h) => text(h))

describe('the sections of a shared cookbook', () => {
  it('hides a section with no recipes, and has no New, Rename or Remove section', async () => {
    role = 'Viewer'
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2))

    expect(headings(app)).toEqual(['Soups 1'])
    expect(app.root.querySelector('[data-section-empty]')).toBeNull()
    expect(app.root.querySelector('button[aria-label="More for Soups"]')).toBeNull()
  })

  it('shows an editor Move to section on a card and sends the order with the sections', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`PUT ${bookPath}/order`]: () => new Response(null, { status: 204 }) })
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2))

    await chooseFromMenu(menuButton(app.root, 'More for Soda bread')!, 'Move to section')
    await vi.waitFor(() => expect(text(dialog()!.querySelector('h2'))).toBe('Move “Soda bread”'))
    const radios = [...dialog()!.querySelectorAll<HTMLElement>('[role="radio"]')]
    expect(radios.map((r) => text(r.closest('label')))).toEqual(['No section', 'Soups', 'Bakes'])
    radios[2]!.click()
    ;[...dialog()!.querySelectorAll('button')].find((b) => text(b) === 'Move')!.click()

    await vi.waitFor(() => expect(text(app.root.querySelector('[data-cookbook-announcement]'))).toBe('Soda bread moved to Bakes.'))
    await vi.waitFor(() => expect(asked(app, 'PUT', `${bookPath}/order`)).toHaveLength(1))
    expect(await asked(app, 'PUT', `${bookPath}/order`)[0]!.json()).toEqual({
      recipeIds: [],
      sections: [
        { id: soupsId, recipeIds: [soupId] },
        { id: emptyId, recipeIds: [breadId] },
      ],
    })
    expect(headings(app)).toEqual(['Soups 1', 'Bakes 1'])
    await vi.waitFor(() => expect(document.activeElement).toBe(menuButton(app.root, 'More for Soda bread')))
  })

  it('does not offer Move to section to a viewer', async () => {
    role = 'Viewer'
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2))

    expect(app.root.querySelector('[data-recipe-menu]')).toBeNull()
  })

  it('lists every section while an editor changes the order, an empty one too', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2))

    await chooseFromMenu(menuButton(app.root, 'More for this cookbook')!, 'Change order')

    await vi.waitFor(() => expect([...app.root.querySelectorAll('[data-section-name]')].map((n) => text(n))).toEqual(['Soups', 'Bakes']))
  })
})
