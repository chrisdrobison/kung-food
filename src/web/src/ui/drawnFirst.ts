/** How many rows a page draws at once, before it knows which are near the view. */
export const ROWS_DRAWN_FIRST = 24

/** Shares the rows drawn at once among a page's lists, in their order, given how long each is. */
export function shareDrawnFirst(lengths: readonly number[]): number[] {
  let left = ROWS_DRAWN_FIRST
  return lengths.map((length) => {
    const first = left
    left = Math.max(0, left - length)
    return first
  })
}
