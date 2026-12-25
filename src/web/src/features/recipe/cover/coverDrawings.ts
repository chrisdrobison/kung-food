import recipeCovers from './recipeCovers.json'

export interface CoverShapes {
  /** Each as centre x, centre y and radius. */
  circles?: ReadonlyArray<readonly number[]>
  paths: readonly string[]
}

/** The line drawings, on a 160 by 120 ground. The server draws its public pages from the same file. */
export const coverDrawings: Record<CoverDrawing, CoverShapes> = recipeCovers.drawings

export type CoverDrawing = keyof typeof recipeCovers.drawings
