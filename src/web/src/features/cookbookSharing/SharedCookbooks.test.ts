import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail, RecipePhotoDetail } from '@/api'
import { clearOffline, readOfflineWithPrefix } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, findMenuButton, openMenu, findMenuEntries } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'
import { findDialog, findRequests, readText } from '@/test/queries'

const base = `/api/households/${householdId}`
const bakeId = '44444444-0000-4000-8000-000000000001'
const bookPath = `${base}/shared-cookbooks/${bakeId}`
const recipePath = `${bookPath}/recipes/${soupId}`

type App = Awaited<ReturnType<typeof mountRoutedApp>>
type Answers = Record<string, (request: Request) => Response | Promise<Response>>

const makeItem = (id: string, title: string, extra: object = {}) => ({ id, title, createdAt: '2026-12-01T10:00:00Z', tags: [] as string[], ...extra })
const photo: RecipePhotoDetail = {
  state: 'Ready',
  width: 1200,
  height: 800,
  placeholder: null,
  version: 'p1',
  failureReason: null,
  variants: [{ edge: 600, width: 600, height: 400 }],
}
const marks = { isNew: false, commentCount: 0, foodConflicts: [] as object[] }
const lentils = makeItem(soupId, 'Lentil soup', {
  photo,
  totalMinutes: 70,
  shared: {
    isNew: true,
    commentCount: 2,
    foodConflicts: [
      { eaterId: 'e2', eaterName: 'Robin', food: 'cilantro', foodName: 'Cilantro', kind: 'Avoids', lineIds: ['a'] },
      { eaterId: 'e1', eaterName: 'Sam', food: 'peanut', foodName: 'Peanut', kind: 'Allergy', lineIds: ['b'] },
    ],
  },
})
const bread = makeItem('55555555-0000-4000-8000-000000000001', 'Soda bread', { shared: marks })

let shared: { id: string; name: string; recipeCount: number; householdName: string; colour: string; cover?: object }[]
let apps: App[]
let removed: number

const imported: RecipeDetail = {
  ...soup,
  photo,
  provenance: { sourceUrl: 'https://www.recipes.example/lentil-soup', method: 'JsonLd', importId: null, importedAt: '2026-12-08T10:00:01Z', parserVersion: 1, kind: 'Url' },
  foodConflicts: [{ eaterId: 'e1', eaterName: 'Sam', food: 'peanut', foodName: 'Peanut', kind: 'Allergy', lineIds: ['flour'] }],
  notes: ['Keeps three days.'],
}

const buildAnswerRoutes = (extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/cookbooks`]: () => Response.json([{ id: 'own', name: 'Weeknights', recipeCount: 1 }]),
  [`GET ${base}/shared-cookbooks`]: () => Response.json(shared),
  [`GET ${bookPath}`]: () =>
    Response.json({ id: bakeId, name: 'Sunday lunches', description: 'Long and slow', householdName: 'The Nguyens', role: 'Viewer', colour: 'Cream', recipes: [lentils, bread], sections: [] }),
  [`GET ${recipePath}`]: () => Response.json(imported),
  [`DELETE ${bookPath}`]: () => {
    removed += 1
    return new Response(null, { status: 204 })
  },
  ...extra,
})

async function open(path: string, extra: Answers = {}, width = 1360) {
  stubViewport(width)
  stubContainerWidth(width - 240)
  const app = await mountRoutedApp(path, buildAnswerRoutes(extra), true)
  apps.push(app)
  return app
}

beforeEach(async () => {
  shared = [{ id: bakeId, name: 'Sunday lunches', recipeCount: 2, householdName: 'The Nguyens', colour: 'Cream' }]
  apps = []
  removed = 0
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  for (const app of apps) {
    app.stop()
    app.unmount()
  }
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('Shared with you', () => {
  it('shows a book for each cookbook shared, with the count and who it is from, under the household\'s own', async () => {
    const app = await open('/cookbooks')
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-cookbook]')).not.toBeNull())

    expect(readText(app.root.querySelector('#shared-with-you'))).toBe('Shared with you')
    const tile = app.root.querySelector('[data-shared-cookbook]')!
    expect(readText(tile.querySelector('[data-cookbook-row-name]'))).toBe('Sunday lunches')
    expect(tile.querySelector('[data-cookbook-cover]')!.getAttribute('data-colour')).toBe('Cream')
    expect(readText(tile.querySelector('[data-cookbook-row-count]'))).toBe('2 recipes')
    expect(readText(tile.querySelector('[data-cookbook-row-who]'))).toBe('From The Nguyens')
    expect(tile.getAttribute('href')).toBe(`/cookbooks/shared/${bakeId}`)
    expect(app.root.querySelectorAll('[data-cookbook-row]')).toHaveLength(1)
  })

  it('reads the photo on a shared cookbook\'s cover through the shared address', async () => {
    shared = [{ ...shared[0]!, cover: { recipeId: soupId, title: 'Lentil soup', chosen: false, photo } }]
    const app = await open('/cookbooks')

    await vi.waitFor(() =>
      expect(app.root.querySelector('[data-shared-cookbook] img')?.getAttribute('src')).toMatch(
        new RegExp(`^${base}/shared-cookbooks/${bakeId}/recipes/${soupId}/photo/`),
      ),
    )
  })

  it('is absent when nothing is shared', async () => {
    shared = []
    const app = await open('/cookbooks')
    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-row]')).not.toBeNull())

    expect(app.root.querySelector('#shared-with-you')).toBeNull()
    expect(app.root.querySelector('[data-shared-cookbook]')).toBeNull()
  })

  it.each(['/cookbooks/join', `/cookbooks/shared/${bakeId}`, `/cookbooks/shared/${bakeId}/recipes/${soupId}`])(
    'keeps Cookbooks current in the side bar on %s',
    async (path) => {
      const app = await open(path)
      await app.settle()

      const current = [...app.root.querySelectorAll('nav a[aria-current="page"]')].map((a) => a.textContent?.trim())
      expect(current).toEqual(['Cookbooks'])
    },
  )
})

describe('a shared cookbook', () => {
  it('shows the recipes as cards that open the shared recipe, with who it is from and no household menus', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2))

    expect(readText(app.root.querySelector('h1'))).toBe('Sunday lunches')
    expect(readText(app.root.querySelector('[data-shared-line]'))).toBe('From The Nguyens · 2 recipes')
    expect(app.root.querySelector('[data-cookbook-header] [data-cookbook-cover]')!.getAttribute('data-colour')).toBe('Cream')
    const cards = [...app.root.querySelectorAll('[data-shared-recipe]')]
    expect(cards.map((c) => readText(c.querySelector('[data-recipe-title]')))).toEqual(['Lentil soup', 'Soda bread'])
    expect(cards[0]!.querySelector('[data-recipe-card]')!.getAttribute('href')).toBe(`/cookbooks/shared/${bakeId}/recipes/${soupId}`)
    expect(cards[0]!.querySelector('img')!.getAttribute('src')).toBe(
      `${base}/shared-cookbooks/${bakeId}/recipes/${soupId}/photo/600.webp?v=p1`,
    )
    expect(app.root.querySelector('[data-recipe-menu]')).toBeNull()
    expect(app.root.querySelector('[data-add-recipes-open]')).toBeNull()
    expect(app.root.querySelector('[data-sort-handle]')).toBeNull()
  })

  it('says on a card the time, who does not eat what with allergies first, New, and how many comments', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelectorAll('[data-shared-recipe]')).toHaveLength(2))

    const [soup, soda] = [...app.root.querySelectorAll('[data-shared-recipe] [data-recipe-card]')]
    expect(readText(soup!.querySelector('[data-recipe-line]'))).toBe('1 hr 10 min · Allergy. Sam: peanut · Robin: cilantro · New')
    expect(readText(soup!.querySelector('[data-recipe-comment-count] .sr-only'))).toBe('2 comments')
    expect(soda!.querySelector('[data-recipe-line]')).toBeNull()
    expect(soda!.querySelector('[data-recipe-comment-count]')).toBeNull()
  })

  it('offers only Remove in its menu, and asks first, with Cancel first', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())

    await openMenu(findMenuButton(app.root, 'More for this cookbook')!)
    expect(findMenuEntries().map((e) => e.textContent?.trim())).toEqual(['Remove'])
    findMenuEntries()[0]!.click()
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())

    expect(readText(findDialog())).toContain('You will need a new link to read it again.')
    const buttons = [...findDialog()!.querySelectorAll('button')].map((b) => readText(b))
    expect(buttons.indexOf('Cancel')).toBeLessThan(buttons.indexOf('Remove'))
    expect(removed).toBe(0)
  })

  it('leaves the cookbook on Remove and goes back to Cookbooks', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())
    await chooseFromMenu(findMenuButton(app.root, 'More for this cookbook')!, 'Remove')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())
    shared = []

    findDialog()!.querySelector<HTMLButtonElement>('[data-shared-cookbook-remove-confirm]')!.click()

    await vi.waitFor(() => expect(app.where().fullPath).toBe('/cookbooks'))
    expect(removed).toBe(1)
    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-row]')).not.toBeNull())
  })

  it('does not close or remove when asked to cancel', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe]')).not.toBeNull())
    await chooseFromMenu(findMenuButton(app.root, 'More for this cookbook')!, 'Remove')
    await vi.waitFor(() => expect(findDialog()).not.toBeNull())

    ;[...findDialog()!.querySelectorAll('button')].find((b) => readText(b) === 'Cancel')!.click()

    await vi.waitFor(() => expect(findDialog()).toBeNull())
    expect(removed).toBe(0)
    expect(app.where().name).toBe('shared-cookbook')
  })

  it('is calmly not found when the cookbook is not shared with this household', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`GET ${bookPath}`]: () => makeProblemResponse(404, 'no-such-cookbook', 'No such cookbook.') })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-not-found]')).not.toBeNull())

    expect(readText(app.root.querySelector('h1'))).toBe('Cookbook not found')
    expect(app.root.querySelector('[data-shared-recipe]')).toBeNull()
  })
})

describe('a shared recipe', () => {
  async function openRecipe(extra: Answers = {}) {
    const app = await open(`/cookbooks/shared/${bakeId}/recipes/${soupId}`, extra)
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-recipe-page]')).not.toBeNull())
    return app
  }

  it('shows the title, who it is from, the way back, the photo, warnings, source, ingredients, method and notes', async () => {
    const app = await openRecipe()

    expect(readText(app.root.querySelector('h1'))).toBe('Lentil soup')
    expect(readText(app.root.querySelector('[data-shared-from]'))).toBe('From The Nguyens')
    expect(app.root.querySelector('[data-recipe-foot] [data-recipe-source]')).not.toBeNull()
    expect(app.root.querySelector('[data-shared-back]')!.getAttribute('href')).toBe(`/cookbooks/shared/${bakeId}`)
    expect(readText(app.root.querySelector('[data-shared-back]'))).toBe('Sunday lunches')
    expect(app.root.querySelector('[data-recipe-photo] img')!.getAttribute('src')).toContain(`/shared-cookbooks/${bakeId}/recipes/${soupId}/photo/`)
    expect(readText(app.root.querySelector('[data-recipe-source] a'))).toContain('recipes.example')
    expect(readText(app.root)).toContain('Contains peanut: Sam is allergic.')
    expect(app.root.querySelectorAll('[data-ingredient]').length).toBeGreaterThan(0)
    expect(readText(app.root)).toContain('Warm the oil.')
    expect(readText(app.root.querySelector('button[data-step-link]'))).toBe('oil')
    expect(readText(app.root.querySelector('[data-notes]'))).toBe('Keeps three days.')
    expect(readText(app.root)).toMatch(/Ingredients.*US/)
  })

  it('has none of the household recipe page\'s controls and no pantry marks', async () => {
    const app = await openRecipe()
    const page = app.root.querySelector('[data-shared-recipe-page]')!

    expect(page.querySelector('button[aria-label="More for this recipe"]')).toBeNull()
    for (const label of ['Start cooking', 'Plan', 'Shop', 'I cooked this', 'Edit', 'Versions', 'Delete']) {
      expect([...page.querySelectorAll('button, a')].some((e) => readText(e) === label)).toBe(false)
    }
    expect(page.querySelector('[data-recipe-tags], [data-verdict-line], [data-last-note], [data-step-timer], [data-fit-words], [data-fit-mark], [data-offline-needs]')).toBeNull()
    expect(app.requests.some((r) => /pantry|cook-log|planned|fit/.test(new URL(r.url).pathname))).toBe(false)
  })

  it('draws a cover when there is no ready photo', async () => {
    const app = await openRecipe({ [`GET ${recipePath}`]: () => Response.json({ ...imported, photo: undefined }) })

    expect(app.root.querySelector('[data-recipe-photo] [data-recipe-cover]')).not.toBeNull()
    expect(app.root.querySelector('[data-recipe-photo] img')).toBeNull()
  })

  it('does not poll for a photo being prepared, and writes nothing of the recipe to this device', async () => {
    const app = await openRecipe({
      [`GET ${recipePath}`]: () => Response.json({ ...imported, photo: { ...imported.photo, state: 'Processing', variants: [] } }),
    })
    await new Promise((resolve) => setTimeout(resolve, 1800))

    expect(findRequests(app, 'GET', recipePath)).toHaveLength(1)
    expect(findRequests(app, 'GET', `${base}/recipes/${soupId}`)).toHaveLength(0)
    expect(await readOfflineWithPrefix('recipe')).toEqual([])
    expect(Object.keys(localStorage).filter((key) => key.includes(soupId))).toEqual([])
  })

  it('is calmly not found when the recipe is not in the cookbook', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}/recipes/${soupId}`, { [`GET ${recipePath}`]: () => makeProblemResponse(404, 'no-such-recipe', 'No such recipe.') })
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-not-found]')).not.toBeNull())

    expect(readText(app.root.querySelector('h1'))).toBe('Recipe not found')
  })
})

describe('a shared cookbook’s header and its phone screen', () => {
  const answerBook = () =>
    Response.json({ id: bakeId, name: 'Sunday lunches', description: 'Long and slow', householdName: 'The Nguyens', role: 'Viewer', colour: 'Cream', cover: { recipeId: soupId, title: 'Lentil soup', chosen: false, photo }, recipes: [lentils, bread], sections: [] })

  it('draws the cover, asking for its photo at the shared address, and the description', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`GET ${bookPath}`]: answerBook })
    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-header] [data-cookbook-cover] img')).not.toBeNull())

    expect(app.root.querySelector('[data-cookbook-header] [data-cookbook-cover] img')!.getAttribute('src')).toMatch(new RegExp(`^${bookPath}/recipes/${soupId}/photo/`))
    expect(readText(app.root.querySelector('[data-cookbook-description]'))).toBe('Long and slow')
  })

  it('has What’s new and its count on a phone, and shows a card’s whole name', async () => {
    const app = await open(`/cookbooks/shared/${bakeId}`, { [`GET ${base}/cookbook-activity`]: () => Response.json([{ cookbookId: bakeId, newCount: 3 }]) }, 375)

    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-activity-open] [data-activity-new-count]'))).toBe('3'))
    expect(app.root.querySelector('[data-activity-open]')!.getAttribute('aria-label')).toBe("What's new, 3 new")
    expect(app.root.querySelector('[data-shared-recipe] [data-recipe-title]')!.className).not.toContain('line-clamp')
  })

  it('has the round back button and the number of comments on a recipe on a phone', async () => {
    const app = await open(
      `/cookbooks/shared/${bakeId}/recipes/${soupId}`,
      { [`GET ${bookPath}`]: answerBook },
      375,
    )
    await vi.waitFor(() => expect(app.root.querySelector('[data-shared-comments-open]')).not.toBeNull())

    expect(app.root.querySelector('a[data-shared-back]')!.getAttribute('aria-label')).toBe('Back to Sunday lunches')
    expect(readText(app.root.querySelector('[data-shared-comments-open] .sm\\:hidden'))).toBe('2')
  })
})
