import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { doughId, makeFraction, household, householdId, makeLine, pizzaId } from '@/test/recipeFakes'
import { readText } from '@/test/queries'

const recipes = `/api/households/${householdId}/recipes`

const makePizzaWith = (dough: Parameters<typeof makeLine>[1]): RecipeDetail => ({
  id: pizzaId,
  title: 'Pizza Margherita',
  createdAt: '2026-12-01T10:00:00Z',
  updatedAt: '2026-12-01T10:00:00Z',
  version: 2,
  ingredientGroups: [{ id: 'pg1', name: null, lines: [makeLine('dough', dough)] }],
  stepGroups: [{ id: 'ps1', name: null, steps: [{ id: 'pa', text: 'Bake it.', links: [] }] }],
})

const twoCups = { text: '2 cups pizza dough', quantity: makeFraction(2), unit: 'cup', food: 'pizza dough' }

const dough: RecipeDetail = {
  id: doughId,
  title: 'Pizza dough',
  createdAt: '2026-12-01T10:00:00Z',
  updatedAt: '2026-12-01T10:00:00Z',
  version: 1,
  ingredientGroups: [{ id: 'dg1', name: null, lines: [makeLine('flour', { text: '3 cups flour', quantity: makeFraction(3), unit: 'cup', food: 'flour' })] }],
  stepGroups: [{ id: 'ds1', name: null, steps: [{ id: 'da', text: 'Knead.', links: [] }] }],
}

const mounted: Awaited<ReturnType<typeof mountRoutedApp>>[] = []

async function open(path: string, pizza: RecipeDetail) {
  const app = await mountRoutedApp(path, {
    'GET /api/auth/me': () => Response.json(cook),
    'GET /api/households': () => Response.json([household]),
    [`GET ${recipes}/${pizzaId}`]: () => Response.json(pizza),
    [`GET ${recipes}/${doughId}`]: () => Response.json(dough),
  })
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipe'))
  return app
}

const linkLine = (app: Awaited<ReturnType<typeof open>>) => readText(app.root.querySelector('[data-sub-recipe]'))

beforeEach(async () => {
  await clearOffline()
  localStorage.clear()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => app.unmount())
  vi.restoreAllMocks()
  document.body.innerHTML = ''
})

describe('a linked line on the recipe page', () => {
  it('says how much of the linked recipe the line asks for, and the link opens it at that scale', async () => {
    const app = await open(`/recipes/${pizzaId}`, makePizzaWith({ ...twoCups, subRecipe: { id: doughId, title: 'Pizza dough', scale: makeFraction(1, 2) } }))

    expect(linkLine(app)).toBe('Recipe: Pizza dough, at ½×')
    expect(app.root.querySelector('[data-not-scaled]')).toBeNull()
    const link = app.root.querySelector<HTMLAnchorElement>('[data-sub-recipe] a')!
    expect(decodeURIComponent(link.getAttribute('href')!)).toBe(`/recipes/${doughId}?scale=1/2`)
  })

  it('multiplies in the scale the page itself is at', async () => {
    localStorage.setItem(`kf-recipe-view:${pizzaId}`, JSON.stringify({ scale: '2' }))
    const app = await open(`/recipes/${pizzaId}`, makePizzaWith({ ...twoCups, subRecipe: { id: doughId, title: 'Pizza dough', scale: makeFraction(1, 2) } }))

    expect(linkLine(app)).toBe('Recipe: Pizza dough, at 1×')
  })

  it('says Not scaled with its reason behind an info button when the line has an amount and no factor', async () => {
    const app = await open(`/recipes/${pizzaId}`, makePizzaWith({ ...twoCups, subRecipe: { id: doughId, title: 'Pizza dough' } }))

    expect(linkLine(app)).toBe('Recipe: Pizza dough · Not scaled')
    expect(decodeURIComponent(app.root.querySelector<HTMLAnchorElement>('[data-sub-recipe] a')!.getAttribute('href')!)).toBe(`/recipes/${doughId}`)
    app.root.querySelector<HTMLElement>('button[aria-label="Why not scaled"]')!.click()
    await vi.waitFor(() => expect(document.body.querySelector('[data-info-content]')).not.toBeNull())
    expect(readText(document.body.querySelector('[data-info-content]'))).toBe(
      'A linked recipe scales when the line and its yield are both weights or both volumes, when the line counts batches (1 batch), or when it counts what the yield counts (2 pie crusts).',
    )
  })

  it('is as it was for a line with no amount', async () => {
    const app = await open(`/recipes/${pizzaId}`, makePizzaWith({ text: 'pizza dough', food: 'pizza dough', subRecipe: { id: doughId, title: 'Pizza dough' } }))

    expect(linkLine(app)).toBe('Recipe: Pizza dough')
    expect(app.root.querySelector('button[aria-label="Why not scaled"]')).toBeNull()
  })
})

describe('a recipe opened from a link with a scale', () => {
  it('takes the scale as its own, keeps it and drops it from the address', async () => {
    const app = await open(`/recipes/${pizzaId}`, makePizzaWith({ ...twoCups, subRecipe: { id: doughId, title: 'Pizza dough', scale: makeFraction(3, 2) } }))

    app.root.querySelector<HTMLAnchorElement>('[data-sub-recipe] a')!.click()
    await vi.waitFor(() => expect(readText(app.root.querySelector('h1'))).toBe('Pizza dough'))

    expect(readText(app.root.querySelector('[data-scale-words]'))).toContain('Scaled by 1½×')
    expect(app.where().fullPath).toBe(`/recipes/${doughId}`)
    expect(JSON.parse(localStorage.getItem(`kf-recipe-view:${doughId}`)!)).toMatchObject({ scale: '3/2' })
  })

  it('ignores a scale that is not one and drops it from the address', async () => {
    const app = await open(`/recipes/${doughId}?scale=lots`, makePizzaWith(twoCups))
    await vi.waitFor(() => expect(readText(app.root.querySelector('h1'))).toBe('Pizza dough'))

    expect(app.root.querySelector('[data-scale-words]')).toBeNull()
    expect(app.where().fullPath).toBe(`/recipes/${doughId}`)
    expect(localStorage.getItem(`kf-recipe-view:${doughId}`)).toBeNull()
  })
})
