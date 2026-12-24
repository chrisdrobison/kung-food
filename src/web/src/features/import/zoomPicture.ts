/** How many times as wide as its frame a picture can be. */
export type Zoom = 1 | 2 | 4

export const zoomIn = (zoom: Zoom): Zoom => (zoom === 1 ? 2 : 4)

export const zoomOut = (zoom: Zoom): Zoom => (zoom === 4 ? 2 : 1)

/** A press on the picture zooms in, and at the largest goes back to the whole picture. */
export const findPressZoom = (zoom: Zoom): Zoom => (zoom === 4 ? 1 : zoomIn(zoom))

interface Point {
  x: number
  y: number
}

/**
 * The scroll position at which the spot of the picture that was at `before` in the frame is at `after`, once the picture is
 * `ratio` times as wide.
 */
export function keepPointInPlace(scroll: { left: number; top: number }, before: Point, after: Point, ratio: number) {
  return { left: (scroll.left + before.x) * ratio - after.x, top: (scroll.top + before.y) * ratio - after.y }
}
