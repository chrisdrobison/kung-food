import 'fake-indexeddb/auto'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { makeCookbookItem } from '@/test/cookbookFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}`
const bookId = '44444444-0000-4000-8000-000000000001'
const recipes = Array.from({ length: 1000 }, (_, at) => makeCookbookItem(`55555555-0000-4000-8000-${String(at).padStart(12, '0')}`, `Recipe ${at}`))
const held = recipes.slice(0, 500)
const sections = Array.from({ length: 25 }, (_, at) => ({
  id: `66666666-0000-4000-8000-${String(at).padStart(12, '0')}`,
  name: `Section ${at}`,
  recipeIds: held.slice(at * 20, at * 20 + 20).map((recipe) => recipe.id),
}))

const open = (path: string) =>
  mountRoutedApp(
    path,
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${base}/recipes`]: () => Response.json(recipes),
      [`GET ${base}/recipes/tags`]: () => Response.json([]),
      [`GET ${base}/cookbooks`]: () => Response.json([]),
      [`GET ${base}/cookbooks/${bookId}`]: () => Response.json({ id: bookId, name: 'Everything', recipes: held, sections }),
      [`GET ${base}/pantry/recipes`]: () => Response.json({ stocked: false, recipes: [] }),
    },
    true,
  )

beforeEach(async () => {
  stubViewport(1280)
  await clearOffline()
})
afterEach(() => vi.unstubAllGlobals())

it('the Recipes page lists 1000 recipes and draws only the first cards', async () => {
  const app = await open('/recipes')
  await vi.waitFor(() => expect(app.root.querySelectorAll('[data-recipe-list] > li')).toHaveLength(1000))

  expect(app.root.querySelectorAll('[data-recipe-card]')).toHaveLength(24)
  expect(app.root.querySelector('[data-chip-key="all"]')!.textContent?.trim()).toBe('All 1000')
})

it('a cookbook draws only the first cards however many sections they are in', async () => {
  const app = await open(`/cookbooks/${bookId}`)
  await vi.waitFor(() => expect(app.root.querySelectorAll('[data-recipe-list] > li')).toHaveLength(500))

  expect(app.root.querySelectorAll('[data-recipe-card]')).toHaveLength(24)
})
