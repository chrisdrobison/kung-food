import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { IngredientLineDetail, RecipeDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { makeFraction, household, householdId, makeLine, soupId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

type Weight = NonNullable<IngredientLineDetail['weight']>
const makeUsda = (grams: number, measure: string, basisGrams: number): Weight => ({
  grams: makeFraction(grams),
  gramsTo: null,
  source: 'usda',
  estimate: true,
  basis: { measure, preparation: null, grams: makeFraction(basisGrams) },
})
const openOwnRecipe = (grams: number, measure: string, basisGrams: number): Weight => ({ ...makeUsda(grams, measure, basisGrams), source: 'household', estimate: false })
const makeFood = (id: string, name: string) => ({ id, name, category: 'BakingStaple', aisle: 'BakingAndSweeteners', scaleMode: 'linear' }) as IngredientLineDetail['knownFood']

let flour: Weight
let eggs: Weight
const makeRecipe = (): RecipeDetail => ({
  id: soupId,
  title: 'Pancakes',
  createdAt: '2026-12-01T10:00:00Z',
  updatedAt: '2026-12-01T10:00:00Z',
  version: 1,
  ingredientGroups: [
    {
      id: 'g1',
      name: null,
      lines: [
        makeLine('flour', { text: '2 cups all-purpose flour', quantity: makeFraction(2), unit: 'cup', food: 'all-purpose flour', knownFood: makeFood('flour', 'Flour'), weight: flour }),
        makeLine('eggs', { text: '3 eggs', quantity: makeFraction(3), food: 'eggs', knownFood: makeFood('egg', 'Egg'), weight: eggs }),
        makeLine('butter', { text: '200 g butter', quantity: makeFraction(200), unit: 'g', food: 'butter', knownFood: makeFood('butter', 'Butter') }),
        makeLine('loose', { text: 'a handful of parsley' }),
      ],
    },
  ],
  stepGroups: [{ id: 's1', name: null, steps: [{ id: 'a', text: 'Whisk the eggs into the flour.', links: [{ lineId: 'eggs', start: 10, length: 4 }, { lineId: 'flour', start: 24, length: 5 }] }] }],
})

const recipePath = `/api/households/${householdId}/recipes/${soupId}`
const weightPath = `/api/households/${householdId}/foods/flour/weights`
let reads: number
let saved: { measure: string; preparation: string | null; grams: string }[]
let removed: URL[]
let refusal: string | null

const buildBaseRoutes = () => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${recipePath}`]: () => {
    reads += 1
    return Response.json(makeRecipe())
  },
  [`PUT ${weightPath}`]: async (request: Request) => {
    if (refusal) return makeProblemResponse(400, 'household-weight-out-of-range', refusal)
    const body = await request.json()
    saved.push(body)
    flour = openOwnRecipe(Number(body.grams) * 2, 'cup', Number(body.grams))
    return Response.json({ foodId: 'flour', ...body })
  },
  [`DELETE ${weightPath}`]: (request: Request) => {
    removed.push(new URL(request.url))
    flour = makeUsda(250, 'cup', 125)
    return new Response(null, { status: 204 })
  },
})

const mounted: { stop: () => void; root: HTMLElement }[] = []

async function open(path = `/recipes/${soupId}`, weightView = true, width = 1360) {
  stubViewport(width)
  stubContainerWidth(width - 240)
  if (weightView) localStorage.setItem(`kf-recipe-view:${soupId}`, JSON.stringify({ scale: '1', units: 'weight', weightUnit: 'g' }))
  const app = await mountRoutedApp(path, buildBaseRoutes(), true)
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipe'))
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>
const amounts = (app: Mounted) => [...app.root.querySelectorAll('[data-ingredient] [data-amount]')].map((a) => a.textContent!.trim())
const findAllCorrectButtons = (app: Mounted) => [...app.root.querySelectorAll<HTMLButtonElement>('[data-correct-weight]')]
const dialog = () => document.querySelector<HTMLElement>('[role="dialog"]')
const inDialog = (selector: string) => dialog()!.querySelector<HTMLElement>(selector)!
const dialogButtons = () => [...dialog()!.querySelectorAll('button')].map((b) => b.textContent!.trim())
const pageNote = (app: Mounted) => app.root.querySelector('main [data-weight-note]')

async function openDialog(app: Mounted, at = 0) {
  findAllCorrectButtons(app)[at]!.click()
  await vi.waitFor(() => expect(dialog()).not.toBeNull())
}

async function type(value: string) {
  const input = inDialog('input') as HTMLInputElement
  input.value = value
  input.dispatchEvent(new Event('input', { bubbles: true }))
  await flushPromises()
}

beforeEach(async () => {
  localStorage.clear()
  sessionStorage.clear()
  await clearOffline()
  flour = makeUsda(250, 'cup', 125)
  eggs = makeUsda(150, 'large', 50)
  reads = 0
  saved = []
  removed = []
  refusal = null
})

afterEach(() => {
  mounted.splice(0).forEach((app) => {
    app.stop()
    app.root.remove()
  })
  document.body.innerHTML = ''
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('correcting a weight on the recipe page', () => {
  it('offers it on each weighed amount in the weight view and nowhere else', async () => {
    const app = await open()
    expect(amounts(app)).toEqual(['~250 g', '~150 g', '200 g', ''])
    expect(findAllCorrectButtons(app).map((b) => b.textContent!.trim())).toEqual(['~250 g', '~150 g'])
    expect(findAllCorrectButtons(app).every((b) => b.matches('[data-amount]'))).toBe(true)
    expect(findAllCorrectButtons(app)[0]!.getAttribute('aria-label')).toBe('about 250 g, estimated')
    expect(app.root.querySelectorAll('[data-weight-estimate]')).toHaveLength(2)

    localStorage.setItem(`kf-recipe-view:${soupId}`, JSON.stringify({ scale: '1', units: 'us' }))
    const us = await open(`/recipes/${soupId}`, false)
    expect(findAllCorrectButtons(us)).toHaveLength(0)
  })

  it('asks in a dialog what one of the measure weighs, in grams, with the weight now', async () => {
    const app = await open()
    await openDialog(app)

    expect(dialog()!.textContent).toContain('Correct weight')
    expect(dialog()!.querySelector('label')!.textContent).toContain('1 cup flour weighs')
    expect((inDialog('input') as HTMLInputElement).value).toBe('125')
    expect(inDialog('[data-field-suffix]').textContent).toBe('g')
    expect(dialog()!.textContent).toContain("Your household's weight replaces USDA's in every recipe.")
    expect(dialogButtons()).toEqual(['Cancel', 'Save'])
  })

  it('names a size by its size: 1 large egg', async () => {
    const app = await open()
    await openDialog(app, 1)

    expect(dialog()!.querySelector('label')!.textContent).toContain('1 large egg weighs')
    expect((inDialog('input') as HTMLInputElement).value).toBe('50')
  })

  it('keeps the grams, reads the recipe again and shows the household weight with no mark', async () => {
    const app = await open()
    await openDialog(app)
    const before = reads

    await type('120')
    inDialog('[data-correct-weight-save]').click()
    await vi.waitFor(() => expect(dialog()).toBeNull())
    await flushPromises()

    expect(saved).toEqual([{ measure: 'cup', preparation: null, grams: '120' }])
    expect(reads).toBe(before + 1)
    expect(amounts(app)).toEqual(['240 g', '~150 g', '200 g', ''])
    expect(findAllCorrectButtons(app)[0]!.getAttribute('aria-label')).toBe('240 g')
    expect(app.root.querySelectorAll('[data-weight-estimate]')).toHaveLength(1)
  })

  it('offers Use USDA\'s weight on a household weight, which takes it back and reads the recipe again', async () => {
    flour = openOwnRecipe(240, 'cup', 120)
    const app = await open()
    await openDialog(app)
    const before = reads
    expect((inDialog('input') as HTMLInputElement).value).toBe('120')
    expect(dialogButtons()).toEqual(['Cancel', "Use USDA's weight", 'Save'])

    inDialog('[data-correct-weight-usda]').click()
    await vi.waitFor(() => expect(dialog()).toBeNull())
    await flushPromises()

    expect(removed.map((url) => url.search)).toEqual(['?measure=cup'])
    expect(reads).toBe(before + 1)
    expect(amounts(app)[0]).toBe('~250 g')
  })

  it('shows the refusal in the dialog and changes nothing', async () => {
    refusal = 'That weight is not plausible. A volume weighs 0.1 to 2.0 g per mL.'
    const app = await open()
    await openDialog(app)
    const before = reads

    await type('1250')
    inDialog('[data-correct-weight-save]').click()
    await expectToast('That weight is not plausible')

    expect(reads).toBe(before)
    expect(amounts(app)[0]).toBe('~250 g')
  })

  it('takes grams in the input also when the view is in ounces', async () => {
    localStorage.setItem(`kf-recipe-view:${soupId}`, JSON.stringify({ scale: '1', units: 'weight', weightUnit: 'oz' }))
    const app = await open(`/recipes/${soupId}`, false)
    expect(amounts(app)[0]).toBe('~9 oz')
    await openDialog(app)

    expect((inDialog('input') as HTMLInputElement).value).toBe('125')
    expect(inDialog('[data-field-suffix]').textContent).toBe('g')
  })

  it('shows the note about estimates only while a line is still a USDA estimate', async () => {
    flour = openOwnRecipe(240, 'cup', 120)
    const app = await open()
    expect(pageNote(app)).not.toBeNull()

    eggs = openOwnRecipe(168, 'large', 56)
    const all = await open(`/recipes/${soupId}`, false)
    expect(amounts(all).slice(0, 2)).toEqual(['240 g', '170 g'])
    expect(pageNote(all)).toBeNull()
  })

  it('shows a household weight in cook mode and offers no correction there', async () => {
    flour = openOwnRecipe(240, 'cup', 120)
    // A phone, where the step has its lines under it.
    const app = await open(`/recipes/${soupId}/cook?step=1`, true, 390)
    await vi.waitFor(() => expect(app.root.querySelector('[data-cook-mode]')).not.toBeNull())

    const steps = [...app.root.querySelectorAll('[data-step-ingredient] [data-amount]')].map((a) => a.textContent!.trim())
    expect(steps).toEqual(['~150 g', '240 g'])
    expect(app.root.querySelectorAll('[data-correct-weight]')).toHaveLength(0)
  })
})
