/** The crop frame as fractions of the turned photo's width and height. */
export interface Frame {
  left: number
  top: number
  right: number
  bottom: number
}

export type Corner = 'top-left' | 'top-right' | 'bottom-left' | 'bottom-right'
export type Turns = 0 | 1 | 2 | 3

export const wholeFrame: Frame = { left: 0, top: 0, right: 1, bottom: 1 }
export const minFraction = 0.1
export const maxSide = 4000
export const smallStep = 0.01
export const bigStep = 0.1

const clamp = (value: number, low: number, high: number) => Math.min(high, Math.max(low, value))

export function moveCorner(frame: Frame, corner: Corner, dx: number, dy: number): Frame {
  const next = { ...frame }
  if (corner.endsWith('left')) next.left = clamp(frame.left + dx, 0, frame.right - minFraction)
  else next.right = clamp(frame.right + dx, frame.left + minFraction, 1)
  if (corner.startsWith('top')) next.top = clamp(frame.top + dy, 0, frame.bottom - minFraction)
  else next.bottom = clamp(frame.bottom + dy, frame.top + minFraction, 1)
  return next
}

export function moveFrame(frame: Frame, dx: number, dy: number): Frame {
  const width = frame.right - frame.left
  const height = frame.bottom - frame.top
  const left = clamp(frame.left + dx, 0, 1 - width)
  const top = clamp(frame.top + dy, 0, 1 - height)
  return { left, top, right: left + width, bottom: top + height }
}

const arrows: Record<string, [number, number]> = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] }

export const isArrow = (key: string) => key in arrows

export function stepCorner(frame: Frame, corner: Corner, key: string, big: boolean): Frame {
  const [x, y] = arrows[key] ?? [0, 0]
  const step = big ? bigStep : smallStep
  return moveCorner(frame, corner, x * step, y * step)
}

export function computeRotatedSize(width: number, height: number, turns: number) {
  return turns % 2 === 0 ? { width, height } : { width: height, height: width }
}

export interface Rect {
  x: number
  y: number
  width: number
  height: number
}

/** The part of the unturned photo, in its own pixels, that the frame shows after `turns` clockwise quarter turns. */
export function computeSourceRect(sourceWidth: number, sourceHeight: number, turns: number, frame: Frame): Rect {
  const turned = computeRotatedSize(sourceWidth, sourceHeight, turns)
  const toSource = (u: number, v: number): [number, number] => {
    switch (((turns % 4) + 4) % 4) {
      case 1:
        return [v, sourceHeight - u]
      case 2:
        return [sourceWidth - u, sourceHeight - v]
      case 3:
        return [sourceWidth - v, u]
      default:
        return [u, v]
    }
  }
  const [x1, y1] = toSource(frame.left * turned.width, frame.top * turned.height)
  const [x2, y2] = toSource(frame.right * turned.width, frame.bottom * turned.height)
  const x = Math.round(Math.min(x1, x2))
  const y = Math.round(Math.min(y1, y2))
  return { x, y, width: Math.max(1, Math.round(Math.max(x1, x2)) - x), height: Math.max(1, Math.round(Math.max(y1, y2)) - y) }
}

/** What to draw and how large the new photo is: the longer side is at most `maxSide`, and a photo is never scaled up. */
export function planOutput(sourceWidth: number, sourceHeight: number, turns: number, frame: Frame) {
  const source = computeSourceRect(sourceWidth, sourceHeight, turns, frame)
  const shown = computeRotatedSize(source.width, source.height, turns)
  const scale = Math.min(1, maxSide / Math.max(shown.width, shown.height))
  return {
    source,
    scale,
    width: Math.max(1, Math.round(shown.width * scale)),
    height: Math.max(1, Math.round(shown.height * scale)),
  }
}
