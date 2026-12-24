import { expect, vi } from 'vitest'
import type { PlannedMealDetail, RecipeListItem, RecipePantryFitItem, ShoppingItemDetail, ShoppingListDetail, WeekPlanDetail } from '@/api'
import type { ShoppingPreview } from '@/features/planning/planningSource'
import { cook } from './authFakes'
import { mountRoutedApp } from './mountRoutedApp'
import { findRequests } from './queries'
import { household, householdId, makeFraction, soup, soupId } from './recipeFakes'
import { stubViewport } from './viewport'

export const base = `/api/households/${householdId}`
export const buildWeekPath = (monday: string) => `${base}/week-plans/${monday}`

export const sam = { id: 'aaaaaaaa-0000-4000-8000-000000000001', name: 'Sam' }
export const robin = { id: 'aaaaaaaa-0000-4000-8000-000000000002', name: 'Robin' }

export const monday = '2026-12-14'
export const tuesday = '2026-12-15'
export const wednesday = '2026-12-16'
export const thursday = '2026-12-17'
export const friday = '2026-12-18'

export const breadId = '55555555-0000-4000-8000-000000000001'

export const makeRecipeItem = (id: string, title: string, over: Partial<RecipeListItem> = {}): RecipeListItem => ({
  id,
  title,
  createdAt: '2026-12-01T10:00:00Z',
  tags: [],
  ...over,
})

export const makeMeal = (id: string, day: string, over: Partial<PlannedMealDetail> = {}): PlannedMealDetail => ({
  id,
  day,
  position: 0,
  kind: 'Recipe',
  recipeGone: false,
  shopped: false,
  scale: makeFraction(1),
  eaterIds: [sam.id, robin.id],
  everyone: true,
  foodConflicts: [],
  outcome: { kind: 'None' },
  recipeId: soupId,
  title: 'Lentil soup',
  ...over,
})

export const makeWeekPlan = (meals: PlannedMealDetail[], week = monday, eaters = [sam, robin]): WeekPlanDetail => ({
  week,
  eaters,
  meals,
  addedToShoppingAt: null,
})

export type Answers = Record<string, (request: Request) => Response | Promise<Response>>

export interface PlanWorld {
  meals: PlannedMealDetail[]
  recipes: RecipeListItem[]
  /** What the pantry says of each recipe; null when it holds nothing. */
  fits: RecipePantryFitItem[] | null
}

export const makeWorld = (): PlanWorld => ({
  meals: [],
  recipes: [makeRecipeItem(soupId, 'Lentil soup'), makeRecipeItem(breadId, 'Soda bread', { totalMinutes: 45 })],
  fits: null,
})

/** The answers of a household whose current week (14 December) holds the world's meals, with its neighbours empty. */
export const buildPlanAnswers = (world: PlanWorld, extra: Answers = {}): Answers => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}/recipes`]: () => Response.json(world.recipes),
  [`GET ${base}/pantry/recipes`]: () => Response.json({ stocked: world.fits !== null, recipes: world.fits ?? [] }),
  [`GET ${base}/recipes/${soupId}`]: () => Response.json(soup),
  [`GET ${buildWeekPath(monday)}`]: () => Response.json(makeWeekPlan(world.meals)),
  [`GET ${buildWeekPath('2026-12-07')}`]: () => Response.json(makeWeekPlan([], '2026-12-07')),
  [`GET ${buildWeekPath('2026-12-21')}`]: () => Response.json(makeWeekPlan([], '2026-12-21')),
  ...extra,
})

export interface PlanOptions {
  path?: string
  width?: number
  pointer?: 'fine' | 'coarse'
}

/** Opens the plan page, on a desktop with a mouse unless said otherwise, and waits for its days. */
export async function openPlan(world: PlanWorld, extra: Answers = {}, { path = '/plan', width = 1360, pointer = 'fine' }: PlanOptions = {}) {
  stubViewport(width, pointer)
  const app = await mountRoutedApp(path, buildPlanAnswers(world, extra), true)
  await vi.waitFor(() => expect(app.root.querySelector('[data-plan-day]')).not.toBeNull())
  return app
}

export type PlanApp = Awaited<ReturnType<typeof mountRoutedApp>>

export const findDay = (app: PlanApp, date: string) => app.root.querySelector<HTMLElement>(`[data-plan-day][data-date="${date}"]`)!
export const findMeal = (app: PlanApp, id: string) => app.root.querySelector<HTMLElement>(`[data-planned-meal][data-meal-id="${id}"]`)!
export const findMealButton = (app: PlanApp, id: string) => findMeal(app, id).querySelector<HTMLButtonElement>('[data-meal-button]')!
export const findCard = (app: PlanApp, recipeId: string) => app.root.querySelector<HTMLButtonElement>(`[data-plan-card][data-recipe-id="${recipeId}"]`)
export const listMealTitles = (app: PlanApp, date: string) =>
  [...findDay(app, date).querySelectorAll('[data-planned-title]')].map((title) => title.textContent!.trim())

/** Waits for a card of the shelf and presses it. */
export async function holdCard(app: PlanApp, recipeId: string) {
  await vi.waitFor(() => expect(findCard(app, recipeId)).not.toBeNull())
  findCard(app, recipeId)!.click()
  await vi.waitFor(() => expect(findCard(app, recipeId)!.getAttribute('aria-pressed')).toBe('true'))
}

/** Presses Undo on the toast that offers it. */
export async function pressUndo() {
  const findUndo = () => [...document.querySelectorAll<HTMLButtonElement>('[role="region"] li button')].find((button) => button.textContent?.trim() === 'Undo')
  await vi.waitFor(() => expect(findUndo()).toBeDefined())
  findUndo()!.click()
}

/** Reads the bodies of the requests sent with this method to this path. */
export const readSentBodies = async (app: PlanApp, method: string, path: string) =>
  Promise.all(findRequests(app, method, path).map((request) => request.clone().json()))

/** Opens a meal's panel by pressing the meal. */
export async function openMealPanel(row: Element) {
  row.querySelector<HTMLButtonElement>('[data-meal-button]')!.click()
  await vi.waitFor(() => expect(document.body.querySelector('[data-dinner-panel]')).not.toBeNull())
}

/** Opens a meal's panel and presses the button the selector finds in it. */
export async function chooseInMealPanel(row: Element, selector: string) {
  await openMealPanel(row)
  document.body.querySelector<HTMLButtonElement>(`[role="dialog"] ${selector}`)!.click()
}

export const riceId = 'f0000000-0000-4000-8000-000000000001'

/** An unticked item of the shopping list that reads "n cup(s)". */
export const makeListItem = (id: string, text: string, over: Partial<ShoppingItemDetail> = {}): ShoppingItemDetail => ({
  id,
  text,
  checked: false,
  amount: { parts: [{ quantity: makeFraction(1), unit: 'cup' }], estimate: false },
  contributions: [],
  ...over,
})

export const makeList = (items: ShoppingItemDetail[], version: ShoppingListDetail['version'] = 1, aisle = 'Produce'): ShoppingListDetail => ({
  version,
  aisles: items.length > 0 ? [{ aisle, items }] : [],
})

/** A thing the dinners need, which comes from one ingredient line. */
export const makeThing = (text: string, lineIds: string[] = [`line-${text}`], foodId?: string) => ({
  text,
  lineIds,
  foodId,
  amount: makeListItem('any', text).amount,
})

export const makePreview = (over: Partial<ShoppingPreview> = {}): ShoppingPreview => ({
  list: makeList([]),
  changed: [],
  changedByRecipe: [],
  things: [],
  stocked: false,
  leftOut: [],
  ...over,
})
