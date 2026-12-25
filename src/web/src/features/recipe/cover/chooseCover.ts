import type { CoverDrawing } from './coverDrawings'
import recipeCovers from './recipeCovers.json'

/** A drawing made from a food; a plate or a pot stands for the rest and borrows one of their colours. */
export type CoverColour = Exclude<CoverDrawing, 'plate' | 'pot'>

export interface Cover {
  drawing: CoverDrawing
  colour: CoverColour
}

const words: Record<CoverColour, string> = recipeCovers.words

const drawingsByWord = new Map(Object.entries(words).flatMap(([drawing, list]) => list.split(' ').map((word) => [word, drawing as CoverColour] as const)))

const borrowed = recipeCovers.borrowed as readonly CoverColour[]

/** The word and what it may be the plain plural of. */
const listSingulars = (word: string) => [word, word.replace(/s$/, ''), word.replace(/es$/, ''), word.replace(/ies$/, 'y')]

/** FNV-1a. */
function hashText(text: string) {
  let hash = 0x811c9dc5
  for (let at = 0; at < text.length; at++) hash = Math.imul(hash ^ text.charCodeAt(at), 0x01000193)
  return hash >>> 0
}

/** The cover of a recipe with no photo: the same for the same title, everywhere. */
export function chooseCover(title: string): Cover {
  const plain = title.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase()
  for (const word of plain.split(/[^a-z]+/)) {
    const named = listSingulars(word).map((singular) => drawingsByWord.get(singular)).find(Boolean)
    if (named) return { drawing: named, colour: named }
  }
  const hash = hashText(title.trim().toLowerCase())
  return { drawing: hash % 2 ? 'pot' : 'plate', colour: borrowed[(hash >>> 1) % borrowed.length]! }
}
