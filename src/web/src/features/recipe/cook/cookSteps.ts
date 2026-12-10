import type { Recipe, Step } from '@/features/recipe/recipeView'

export interface CookStep {
  step: Step
  /** The step's group name, when it has one. */
  group: string | null
}

/** Every step of the recipe in order, numbered across all step groups. */
export const cookSteps = (recipe: Pick<Recipe, 'stepGroups'>): CookStep[] =>
  recipe.stepGroups.flatMap((group) => group.steps.map((step) => ({ step, group: group.title })))

/** The step a `?step=` value names, from 1; step 1 for anything that is not a step; null when there is no value. */
export function stepFromQuery(value: unknown, total: number): number | null {
  const text = Array.isArray(value) ? value[0] : value
  if (text === undefined || text === null || text === '') return null
  const wanted = typeof text === 'string' && /^\d{1,6}$/.test(text) ? Number(text) : 0
  return wanted >= 1 && wanted <= total ? wanted : 1
}

const keyFor = (recipeId: string) => `kf-cook:${recipeId}`

export interface CookProgress {
  step: number
  ticked: string[]
}

/** The step and ticks kept for this session, unless they were saved for another version of the recipe. */
export function readProgress(recipeId: string, version: number, total: number): CookProgress | null {
  try {
    const saved = JSON.parse(sessionStorage.getItem(keyFor(recipeId)) ?? 'null') as {
      version?: unknown
      step?: unknown
      ticked?: unknown
    } | null
    if (!saved || saved.version !== version) {
      sessionStorage.removeItem(keyFor(recipeId))
      return null
    }
    const step = typeof saved.step === 'number' && saved.step >= 1 && saved.step <= total ? saved.step : 1
    const ticked = Array.isArray(saved.ticked) ? saved.ticked.filter((id): id is string => typeof id === 'string') : []
    return { step, ticked }
  } catch {
    return null
  }
}

export function writeProgress(recipeId: string, version: number, progress: CookProgress) {
  try {
    sessionStorage.setItem(keyFor(recipeId), JSON.stringify({ version, ...progress }))
  } catch {
    // Without storage the place is kept only while cook mode stays open.
  }
}

export function clearProgress(recipeId: string) {
  try {
    sessionStorage.removeItem(keyFor(recipeId))
  } catch {
    // Nothing kept, nothing to clear.
  }
}

export const SWIPE_MIN_PX = 60

/** 1 for a swipe to the left (next), -1 for the right (back), 0 for anything not deliberate: short, or not mostly sideways. */
export function swipeDirection(dx: number, dy: number): 1 | -1 | 0 {
  if (Math.abs(dx) < SWIPE_MIN_PX || Math.abs(dx) < 2 * Math.abs(dy)) return 0
  return dx < 0 ? 1 : -1
}
