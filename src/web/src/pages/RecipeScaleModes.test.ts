import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { IngredientLineDetail, RecipeDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { makeFraction, household, householdId, makeLine, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

type KnownFood = NonNullable<IngredientLineDetail['knownFood']>
const makeKnown = (id: string, name: string, scaleMode: KnownFood['scaleMode'] | undefined): KnownFood =>
  ({ id, name, category: 'Spice', aisle: 'SpicesAndSeasonings', ...(scaleMode ? { scaleMode } : {}) }) as KnownFood

const makeRecipe = (scaleMode: { salt?: KnownFood['scaleMode']; eggs?: KnownFood['scaleMode'] } = { salt: 'sublinear', eggs: 'discrete' }): RecipeDetail => ({
  id: soupId,
  title: 'Custard',
  createdAt: '2026-12-01T10:00:00Z',
  updatedAt: '2026-12-01T10:00:00Z',
  version: 1,
  ingredientGroups: [
    {
      id: 'g1',
      name: null,
      lines: [
        makeLine('salt', { text: '1 tsp salt', quantity: makeFraction(1), unit: 'tsp', food: 'salt', knownFood: makeKnown('salt', 'Salt', scaleMode.salt) }),
        makeLine('flour', { text: '1 cup flour', quantity: makeFraction(1), unit: 'cup', food: 'flour', knownFood: makeKnown('flour', 'Flour', 'linear') }),
        makeLine('eggs', { text: '3 eggs', quantity: makeFraction(3), food: 'eggs', knownFood: makeKnown('egg', 'Egg', scaleMode.eggs) }),
      ],
    },
  ],
  stepGroups: [{ id: 's1', name: null, steps: [{ id: 'a', text: 'Whisk the eggs with salt.', links: [{ lineId: 'salt', start: 20, length: 4 }] }] }],
})

const makeByPurpose = (): RecipeDetail => ({
  ...makeRecipe(),
  ingredientGroups: [
    {
      id: 'g1',
      name: null,
      lines: [
        makeLine('butter', { text: '2 tbsp butter, for greasing', quantity: makeFraction(2), unit: 'tbsp', food: 'butter', note: 'for greasing', knownFood: makeKnown('butter', 'Butter', 'linear') }),
        makeLine('parsley', { text: '1 tbsp parsley, chopped, for garnish', quantity: makeFraction(1), unit: 'tbsp', food: 'parsley', note: 'chopped, for garnish', knownFood: makeKnown('parsley', 'Parsley', 'linear') }),
      ],
    },
  ],
  stepGroups: [{ id: 's1', name: null, steps: [{ id: 'a', text: 'Grease the tin with butter.', links: [{ lineId: 'butter', start: 20, length: 6 }] }] }],
})

const recipePath = `GET /api/households/${householdId}/recipes/${soupId}`
const buildAnswerRoutes = (detail: RecipeDetail) => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [recipePath]: () => Response.json(detail),
})
const setScale = (scale: string) => localStorage.setItem(`kf-recipe-view:${soupId}`, JSON.stringify({ scale, units: 'us' }))

const mounted: { stop: () => void; root: HTMLElement }[] = []

async function open(path: string, detail: RecipeDetail, width = 1360) {
  stubViewport(width)
  stubContainerWidth(width)
  const app = await mountRoutedApp(path, buildAnswerRoutes(detail), true)
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipe'))
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const readLines = (app: Mounted) =>
  [...app.root.querySelectorAll('[data-ingredient]')].map((li) => ({
    amount: li.querySelector('[data-amount]')!.textContent!.replace(/\s+/g, ' ').trim(),
    flagged: li.querySelector('[data-taste-adjust]') !== null,
  }))

beforeEach(async () => {
  localStorage.clear()
  sessionStorage.clear()
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => {
    app.stop()
    app.root.remove()
  })
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('scale modes on the recipe page', () => {
  it('says taste and adjust after a seasoning scaled up and nothing after flour', async () => {
    setScale('2')
    const app = await open(`/recipes/${soupId}`, makeRecipe())

    expect(readLines(app)).toEqual([
      { amount: '2 tsp', flagged: true },
      { amount: '2 cups', flagged: false },
      { amount: '6', flagged: false },
    ])
  })

  it('shows the whole numbers around a count that cannot be split', async () => {
    setScale('1/2')
    const app = await open(`/recipes/${soupId}`, makeRecipe())

    expect(readLines(app).map((l) => l.amount)).toEqual(['½ tsp', '½ cup', '1 to 2'])
    expect(readLines(app).some((l) => l.flagged)).toBe(false)
  })

  it('shows a fixed line as written with not scaled, and a garnish as to taste', async () => {
    setScale('2')
    const app = await open(`/recipes/${soupId}`, makeByPurpose())

    const rows = [...app.root.querySelectorAll('[data-ingredient]')].map((li) => ({
      amount: li.querySelector('[data-amount]')!.textContent!.replace(/\s+/g, ' ').trim(),
      notScaled: li.querySelector('[data-not-scaled]')?.textContent,
      flagged: li.querySelector('[data-taste-adjust]') !== null,
    }))
    expect(rows).toEqual([
      { amount: '2 tbsp', notScaled: 'not scaled', flagged: false },
      { amount: 'to taste', notScaled: undefined, flagged: false },
    ])
  })

  it('reads a recipe kept before scale modes as linear', async () => {
    setScale('1/2')
    const app = await open(`/recipes/${soupId}`, makeRecipe({}))
    expect(readLines(app)[2]!.amount).toBe('1½')

    localStorage.clear()
    setScale('2')
    const doubled = await open(`/recipes/${soupId}`, makeRecipe({}))
    expect(readLines(doubled)[0]).toEqual({ amount: '2 tsp', flagged: false })
  })
})

describe('scale modes in cook mode', () => {
  const sheet = () => document.body.querySelector<HTMLElement>('[role="dialog"]')

  it('shows the same amounts and words in the ingredient sheet and the step', async () => {
    setScale('2')
    const app = await open(`/recipes/${soupId}/cook?step=1`, makeRecipe(), 390)

    // The step also says eggs, which is found and listed before the salt.
    const step = [...app.root.querySelectorAll('[data-step-ingredient]')].find((li) => li.querySelector('[data-name]')!.textContent === 'salt')!
    expect(step.querySelector('[data-taste-adjust]')).not.toBeNull()
    expect(step.querySelector('[data-amount]')!.textContent).toContain('2 tsp')

    app.root.querySelector<HTMLButtonElement>('[aria-label="All ingredients"]')!.click()
    await vi.waitFor(() => expect(sheet()).not.toBeNull())
    await flushPromises()
    const rows = [...sheet()!.querySelectorAll('[data-cook-ingredient]')].map((li) => li.textContent!.replace(/\s+/g, ' ').trim())
    expect(rows).toEqual(['2 tsp salt, taste and adjust', '2 cups flour', '6 eggs'])
  })

  it('shows a count that cannot be split as the whole numbers around it', async () => {
    setScale('1/2')
    const app = await open(`/recipes/${soupId}/cook?step=1`, makeRecipe(), 390)

    app.root.querySelector<HTMLButtonElement>('[aria-label="All ingredients"]')!.click()
    await vi.waitFor(() => expect(sheet()).not.toBeNull())
    await flushPromises()
    expect([...sheet()!.querySelectorAll('[data-cook-ingredient]')].map((li) => li.textContent!.replace(/\s+/g, ' ').trim())).toEqual([
      '½ tsp salt',
      '½ cup flour',
      '1 to 2 eggs',
    ])
  })

  it('says not scaled for a fixed line in the ingredient sheet and under the step', async () => {
    setScale('2')
    const app = await open(`/recipes/${soupId}/cook?step=1`, makeByPurpose(), 390)

    expect(app.root.querySelector('[data-step-ingredient] [data-not-scaled]')!.textContent).toBe('not scaled')

    app.root.querySelector<HTMLButtonElement>('[aria-label="All ingredients"]')!.click()
    await vi.waitFor(() => expect(sheet()).not.toBeNull())
    await flushPromises()
    const rows = [...sheet()!.querySelectorAll('[data-cook-ingredient]')].map((li) => li.textContent!.replace(/\s+/g, ' ').trim())
    expect(rows).toEqual(['2 tbsp butter, for greasing, not scaled', 'to taste parsley, chopped, for garnish'])
  })
})
