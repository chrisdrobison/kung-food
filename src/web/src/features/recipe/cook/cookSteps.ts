import type { Recipe, Step } from '@/features/recipe/recipeModel'

export interface CookStep {
  step: Step
  /** The step's group name, when it has one. */
  group: string | null
}

/** Every step of the recipe in order, numbered across all step groups. */
export const buildCookSteps = (recipe: Pick<Recipe, 'stepGroups'>): CookStep[] =>
  recipe.stepGroups.flatMap((group) => group.steps.map((step) => ({ step, group: group.title })))

/**
 * What a step's timer is called: the words of its ingredient when it names exactly one, otherwise its number, with its group's
 * name when it has one. Links made by hand decide alone when there are any.
 */
export function nameStepTimer(steps: readonly CookStep[], isIngredient: (lineId: string) => boolean, step: number): string {
  const entry = steps[step - 1]
  const known = (entry?.step.links ?? []).filter((link) => link.lineIds.some(isIngredient)).sort((a, b) => a.start - b.start)
  const byHand = known.filter((link) => !link.found)
  const links = byHand.length > 0 ? byHand : known
  const [first] = links
  if (first && new Set(links.flatMap((link) => link.lineIds.filter(isIngredient))).size === 1) {
    const words = entry!.step.text.slice(first.start, first.start + first.length)
    return words.charAt(0).toUpperCase() + words.slice(1)
  }
  return entry?.group ? `Step ${step} (${entry.group})` : `Step ${step}`
}

/** The step a `?step=` value names, from 1; step 1 for anything that is not a step; null when there is no value. */
export function parseStepFromQuery(value: unknown, total: number): number | null {
  const text = Array.isArray(value) ? value[0] : value
  if (text === undefined || text === null || text === '') return null
  const wanted = typeof text === 'string' && /^\d{1,6}$/.test(text) ? Number(text) : 0
  return wanted >= 1 && wanted <= total ? wanted : 1
}

const buildProgressKey = (recipeId: string) => `kf-cook:${recipeId}`

export interface CookProgress {
  /** 0 is Get ready. */
  step: number
  ticked: string[]
}

/** The step and ticks kept for this session, unless they were saved for another version of the recipe. */
export function readProgress(recipeId: string, version: number, total: number): CookProgress | null {
  try {
    const saved = JSON.parse(sessionStorage.getItem(buildProgressKey(recipeId)) ?? 'null') as {
      version?: unknown
      step?: unknown
      ticked?: unknown
    } | null
    if (!saved || saved.version !== version) {
      sessionStorage.removeItem(buildProgressKey(recipeId))
      return null
    }
    const step = typeof saved.step === 'number' && saved.step >= 0 && saved.step <= total ? saved.step : 1
    const ticked = Array.isArray(saved.ticked) ? saved.ticked.filter((id): id is string => typeof id === 'string') : []
    return { step, ticked }
  } catch {
    return null
  }
}

export function writeProgress(recipeId: string, version: number, progress: CookProgress) {
  try {
    sessionStorage.setItem(buildProgressKey(recipeId), JSON.stringify({ version, ...progress }))
  } catch {
    // Without storage the place is kept only while cook mode stays open.
  }
}

export function clearProgress(recipeId: string) {
  try {
    sessionStorage.removeItem(buildProgressKey(recipeId))
  } catch {
    // Nothing kept, nothing to clear.
  }
}

export const SWIPE_MIN_PX = 60

/** 1 for a swipe to the left (next), -1 for the right (back), 0 for anything not deliberate: short, or not mostly sideways. */
export function getSwipeDirection(dx: number, dy: number): 1 | -1 | 0 {
  if (Math.abs(dx) < SWIPE_MIN_PX || Math.abs(dx) < 2 * Math.abs(dy)) return 0
  return dx < 0 ? 1 : -1
}
