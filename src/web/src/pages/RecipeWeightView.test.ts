import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { IngredientLineDetail, RecipeDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { readMenuEntries } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { chooseFactor, chooseUnits, findUnitsButton } from '@/test/recipeToolbar'
import { makeFraction, household, householdId, makeLine, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const makeEstimate = (grams: number, gramsTo: number | null = null): IngredientLineDetail['weight'] => ({
  grams: makeFraction(grams),
  gramsTo: gramsTo === null ? null : makeFraction(gramsTo),
  source: 'usda',
  estimate: true,
  basis: { measure: 'cup', preparation: null, grams: makeFraction(grams) },
})

const bakes: RecipeDetail = {
  id: soupId,
  title: 'Shortbread',
  createdAt: '2026-12-01T10:00:00Z',
  updatedAt: '2026-12-01T10:00:00Z',
  version: 1,
  yield: { amount: makeFraction(4), amountTo: null, unit: 'servings' },
  ingredientGroups: [
    {
      id: 'g1',
      name: null,
      lines: [
        makeLine('flour', { text: '2 cups all-purpose flour', quantity: makeFraction(2), unit: 'cup', food: 'all-purpose flour', weight: makeEstimate(250) }),
        makeLine('butter', { text: '200 g butter', quantity: makeFraction(200), unit: 'g', food: 'butter' }),
        makeLine('salt', { text: '1/2 tsp salt', quantity: makeFraction(1, 2), unit: 'tsp', food: 'salt', weight: makeEstimate(3) }),
        makeLine('garlic', { text: '2 to 3 cloves garlic', quantity: makeFraction(2), quantityTo: makeFraction(3), food: 'garlic', weight: makeEstimate(6, 9) }),
        makeLine('nectar', { text: '1 cup dragon fruit nectar', quantity: makeFraction(1), unit: 'cup', food: 'dragon fruit nectar' }),
        makeLine('loose', { text: 'a handful of parsley' }),
      ],
    },
  ],
  stepGroups: [
    {
      id: 's1',
      name: null,
      steps: [
        {
          id: 'a',
          text: 'Rub the butter into the flour.',
          links: [
            { lineId: 'butter', start: 9, length: 6 },
            { lineId: 'flour', start: 24, length: 5 },
          ],
        },
        { id: 'b', text: 'Bake.', links: [] },
      ],
    },
  ],
}

const recipePath = `GET /api/households/${householdId}/recipes/${soupId}`
const buildAnswerRoutes = (detail: RecipeDetail = bakes) => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [recipePath]: () => Response.json(detail),
})
const throwOfflineError = () => {
  throw new TypeError('Failed to fetch')
}

const mounted: { stop: () => void; root: HTMLElement }[] = []

async function open(path = `/recipes/${soupId}`, table: Record<string, () => Response> = buildAnswerRoutes()) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(path, table, true)
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipe'))
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const amounts = (app: Mounted) => [...app.root.querySelectorAll('[data-ingredient] [data-amount]')].map((a) => a.textContent!.trim())
const setView = (units: string, scale = '1', weightUnit?: string) =>
  localStorage.setItem(`kf-recipe-view:${soupId}`, JSON.stringify({ scale, units, ...(weightUnit ? { weightUnit } : {}) }))
const pageNote = (app: Mounted) => app.root.querySelector('[data-weight-note]')?.textContent?.trim()
const findInfoButton = (app: Mounted, within = 'main') =>
  app.root.querySelector<HTMLElement>(`${within} button[aria-label="About estimated weights"]`)
async function openNote(app: Mounted, within = 'main', inside = 'body') {
  findInfoButton(app, within)!.click()
  await vi.waitFor(() => expect(document.querySelector(`${inside} [data-weight-note]`)).not.toBeNull())
  return document.querySelector(`${inside} [data-weight-note]`)!
}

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

describe('the weight view of a recipe', () => {
  it('is Grams and Ounces in the units menu, beside US and Metric, and US is the start', async () => {
    const app = await open()
    const entries = await readMenuEntries(findUnitsButton(app.root))
    expect(entries.map((e) => [e.textContent!.trim(), e.getAttribute('aria-checked')])).toEqual([
      ['US', 'true'],
      ['Metric', 'false'],
      ['Grams', 'false'],
      ['Ounces', 'false'],
    ])
    expect(findUnitsButton(app.root).getAttribute('aria-label')).toBe('Units: US')
    expect(amounts(app)[0]).toBe('2 cups')
    expect(pageNote(app)).toBeUndefined()
  })

  it('shows an estimated weight with a mark, a stated weight without, a small volume as a volume, a range as a range and the rest as metric', async () => {
    const app = await open()
    await chooseUnits(app.root, 'Grams')

    expect(amounts(app)).toEqual(['~250 g', '200 g', '½ tsp', '~6 to 9 g', '240 mL', ''])
  })

  it('scales an estimate exactly with the factor', async () => {
    const app = await open()
    await chooseUnits(app.root, 'Grams')
    await chooseFactor(app.root, '2×')

    expect(amounts(app)).toEqual(['~500 g', '400 g', '1 tsp', '~10 to 20 g', '475 mL', ''])
  })

  it('scales an estimate by servings: 6 servings of a recipe for 4 is a factor of one and a half', async () => {
    const app = await open()
    await chooseUnits(app.root, 'Grams')
    const field = app.root.querySelector<HTMLInputElement>('input[name="servings"]')!
    field.value = '6'
    field.dispatchEvent(new Event('input', { bubbles: true }))
    field.dispatchEvent(new Event('change', { bubbles: true }))
    await flushPromises()

    expect(amounts(app).slice(0, 3)).toEqual(['~380 g', '300 g', '¾ tsp'])
  })

  it('gives each estimate an accessible name in words and never a bare mark', async () => {
    const app = await open()
    await chooseUnits(app.root, 'Grams')

    const marked = [...app.root.querySelectorAll('[data-weight-estimate]')]
    expect(marked.map((m) => [m.getAttribute('role'), m.getAttribute('aria-label')])).toEqual([
      ['img', 'about 250 g, estimated'],
      ['img', 'about 6 to 9 g, estimated'],
    ])
    expect(marked.every((m) => m.matches('[data-amount]'))).toBe(true)
  })

  it('says what the mark means under the ingredients, and only when a line is an estimate', async () => {
    const app = await open()
    await chooseUnits(app.root, 'Grams')
    expect(pageNote(app)).toBe('~ means about: the weight is estimated from averages for that food.')

    await chooseUnits(app.root, 'Metric')
    expect(pageNote(app)).toBeUndefined()
  })

  it('has no note and no mark for a recipe with nothing to weigh', async () => {
    const plain = { ...bakes, ingredientGroups: [{ id: 'g', name: null, lines: [bakes.ingredientGroups[0]!.lines[1]!, bakes.ingredientGroups[0]!.lines[4]!] }] }
    const app = await open(`/recipes/${soupId}`, buildAnswerRoutes(plain))
    await chooseUnits(app.root, 'Grams')

    expect(amounts(app)).toEqual(['200 g', '240 mL'])
    expect(pageNote(app)).toBeUndefined()
    expect(app.root.querySelector('[data-weight-estimate]')).toBeNull()
  })

  it('is kept for the recipe like the other two and comes back when it is opened again', async () => {
    const first = await open()
    await chooseUnits(first.root, 'Grams')
    expect(JSON.parse(localStorage.getItem(`kf-recipe-view:${soupId}`)!)).toEqual({ scale: '1', units: 'weight', weightUnit: 'g' })
    first.stop()
    first.root.remove()

    const second = await open()
    expect(amounts(second)[0]).toBe('~250 g')
  })

  it('shows a recipe cached before weights existed with no weights', async () => {
    const cached = JSON.parse(JSON.stringify(bakes)) as RecipeDetail
    for (const lineDetail of cached.ingredientGroups[0]!.lines) delete (lineDetail as { weight?: unknown }).weight
    const app = await open(`/recipes/${soupId}`, buildAnswerRoutes(cached))
    await chooseUnits(app.root, 'Grams')

    expect(amounts(app)).toEqual(['475 mL', '200 g', '½ tsp', '2 to 3', '240 mL', ''])
    expect(pageNote(app)).toBeUndefined()
  })

  it('still shows the weights offline for a recipe opened before', async () => {
    const first = await open()
    first.stop()
    first.root.remove()
    setView('weight')

    localStorage.setItem('kf-signed-in', '1')
    const second = await open(`/recipes/${soupId}`, { 'GET /api/auth/me': throwOfflineError, 'GET /api/households': throwOfflineError, [recipePath]: throwOfflineError })

    expect(second.root.querySelector('main')!.textContent).toContain('saved on this device')
    expect(amounts(second)[0]).toBe('~250 g')
    expect(pageNote(second)).toBeDefined()
  })
})

describe('the weight view in ounces', () => {
  it('shows estimates in ounces with the mark, own weights as the US view shows them and the rest as US', async () => {
    const app = await open()
    await chooseUnits(app.root, 'Ounces')

    expect(amounts(app)).toEqual(['~9 oz', '7 oz', '½ tsp', '~¼ to ¼ oz', '1 cup', ''])
    expect(pageNote(app)).toBe('~ means about: the weight is estimated from averages for that food.')
  })

  it('scales in ounces and crosses into pounds', async () => {
    const app = await open()
    await chooseUnits(app.root, 'Ounces')
    await chooseFactor(app.root, '2×')

    expect(amounts(app).slice(0, 2)).toEqual(['~1 lb + 2 oz', '14 oz'])
  })

  it('says each estimate in words, with ounces and pounds spelled out', async () => {
    const app = await open()
    await chooseUnits(app.root, 'Ounces')
    expect([...app.root.querySelectorAll('[data-weight-estimate]')].map((m) => m.getAttribute('aria-label'))[0]).toBe('about 9 ounces, estimated')

    await chooseFactor(app.root, '2×')
    expect([...app.root.querySelectorAll('[data-weight-estimate]')].map((m) => m.getAttribute('aria-label'))[0]).toBe('about 1 pound + 2 ounces, estimated')
  })

  it('is kept on the device and comes back, and going back to grams is kept too', async () => {
    const first = await open()
    await chooseUnits(first.root, 'Ounces')
    expect(JSON.parse(localStorage.getItem(`kf-recipe-view:${soupId}`)!)).toEqual({ scale: '1', units: 'weight', weightUnit: 'oz' })
    first.stop()
    first.root.remove()

    const second = await open()
    expect(amounts(second)[0]).toBe('~9 oz')
    await chooseUnits(second.root, 'Grams')
    expect(JSON.parse(localStorage.getItem(`kf-recipe-view:${soupId}`)!).weightUnit).toBe('g')
  })
})

describe('cook mode in the weight view', () => {
  const readStepRows = (app: Mounted) =>
    [...app.root.querySelectorAll('[data-step-ingredient]')].map((li) => [li.querySelector('[data-amount]')!.textContent!.trim(), li.querySelector('[data-name]')!.textContent!.trim()])

  it('shows the linked ingredients with the same weights and the same note', async () => {
    setView('weight')
    const app = await open(`/recipes/${soupId}/cook`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-cook-mode]')).not.toBeNull())

    expect(readStepRows(app)).toEqual([
      ['200 g', 'butter'],
      ['~250 g', 'all-purpose flour'],
    ])
    expect(app.root.querySelectorAll('[data-step-ingredient] [data-weight-estimate]')).toHaveLength(1)
    expect((await openNote(app, '[data-step-ingredients]', '#kf-night')).textContent).toBe('~ means about: the weight is estimated from averages for that food.')
    expect([...app.root.querySelectorAll('[data-inline-amount]')].map((a) => a.textContent!.trim())).toEqual(['(200 g)', '(~250 g)'])
  })

  it('follows the scale too', async () => {
    setView('weight', '2')
    const app = await open(`/recipes/${soupId}/cook`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-cook-mode]')).not.toBeNull())

    expect(readStepRows(app).map(([amount]) => amount)).toEqual(['400 g', '~500 g'])
  })

  it('follows grams or ounces, with the same marks and note', async () => {
    setView('weight', '1', 'oz')
    const app = await open(`/recipes/${soupId}/cook`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-cook-mode]')).not.toBeNull())

    expect(readStepRows(app)).toEqual([
      ['7 oz', 'butter'],
      ['~9 oz', 'all-purpose flour'],
    ])
    expect(app.root.querySelector('[data-step-ingredient] [data-weight-estimate]')!.getAttribute('aria-label')).toBe('about 9 ounces, estimated')
    expect(findInfoButton(app, '[data-step-ingredients]')).not.toBeNull()
    expect([...app.root.querySelectorAll('[data-inline-amount]')].map((a) => a.textContent!.trim())).toEqual(['(7 oz)', '(~9 oz)'])
  })

  it('shows US amounts and no note when the recipe is in the US view', async () => {
    setView('us')
    const app = await open(`/recipes/${soupId}/cook`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-cook-mode]')).not.toBeNull())

    expect(readStepRows(app).map(([amount]) => amount)).toEqual(['7 oz', '2 cups'])
    expect(findInfoButton(app, '[data-cook-mode]')).toBeNull()
  })

  it('gives the ingredient list the weights and the estimate in words', async () => {
    setView('weight')
    const app = await open(`/recipes/${soupId}/cook`)
    await vi.waitFor(() => expect(app.root.querySelector('[data-cook-mode]')).not.toBeNull())
    ;[...app.root.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent?.trim() === 'Ingredients')!.click()
    await flushPromises()

    const sheet = [...document.querySelectorAll('[data-cook-ingredient]')]
    expect(sheet[0]!.textContent).toContain('~250 g all-purpose flour')
    expect(sheet[0]!.querySelector('[role="img"]')!.getAttribute('aria-label')).toBe('about 250 g, estimated')
    expect(sheet[1]!.textContent).toContain('200 g butter')
  })
})
