import type { Recipe, Step, StepPiece } from '@/features/recipe/recipeModel'
import type { StepTime } from './stepTimes'

export interface CookStep {
  step: Step
  /** The step's group name, when it has one. */
  group: string | null
}

/** Every step of the recipe in order, numbered across all step groups. */
export const buildCookSteps = (recipe: Pick<Recipe, 'stepGroups'>): CookStep[] =>
  recipe.stepGroups.flatMap((group) => group.steps.map((step) => ({ step, group: group.title })))

/** What a step's timer is called: its number, with its group's name when it has one. */
export const formatStepName = (steps: readonly CookStep[], step: number) => {
  const group = steps[step - 1]?.group
  return group ? `Step ${step} (${group})` : `Step ${step}`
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
    const step = typeof saved.step === 'number' && saved.step >= 1 && saved.step <= total ? saved.step : 1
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

export interface StepSegment {
  text: string
  lineId?: string
  time?: StepTime
}

/** The step cut into plain text, linked mentions and times; a time touching a linked mention is left out and returned as unplaced. */
export function splitStepIntoSegments(
  pieces: StepPiece[],
  times: StepTime[],
  isLinked: (lineId: string) => boolean,
): { segments: StepSegment[]; unplaced: StepTime[] } {
  const spans: { at: number; end: number }[] = []
  let offset = 0
  for (const piece of pieces) {
    if (piece.lineId && isLinked(piece.lineId)) spans.push({ at: offset, end: offset + piece.text.length })
    offset += piece.text.length
  }
  const touchesLink = (time: StepTime) => spans.some((span) => time.start < span.end && time.start + time.length > span.at)
  const placed = times.filter((time) => !touchesLink(time))

  const segments: StepSegment[] = []
  offset = 0
  for (const piece of pieces) {
    const end = offset + piece.text.length
    if (piece.lineId && isLinked(piece.lineId)) segments.push(piece)
    else {
      let at = offset
      for (const time of placed.filter((t) => t.start >= offset && t.start + t.length <= end)) {
        if (time.start > at) segments.push({ text: slicePieceText(piece, offset, at, time.start) })
        segments.push({
          text: slicePieceText(piece, offset, time.start, time.start + time.length),
          time,
        })
        at = time.start + time.length
      }
      if (at < end) segments.push({ text: slicePieceText(piece, offset, at, end) })
    }
    offset = end
  }
  return { segments, unplaced: times.filter(touchesLink) }
}

const slicePieceText = (piece: StepPiece, offset: number, from: number, to: number) => piece.text.slice(from - offset, to - offset)
