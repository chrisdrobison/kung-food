import { describe, expect, it } from 'vitest'
import { maxSide, minFraction, moveCorner, moveFrame, planOutput, computeRotatedSize, computeSourceRect, stepCorner, wholeFrame, type Frame } from './crop'

const makeHalf = (frame: Frame, width: number, height: number) => ({ w: (frame.right - frame.left) * width, h: (frame.bottom - frame.top) * height })

describe('the crop frame', () => {
  it('starts as the whole photo', () => {
    expect(wholeFrame).toEqual({ left: 0, top: 0, right: 1, bottom: 1 })
  })

  it('crops a 1000 by 800 photo to 500 by 800 when the right edge moves in to half', () => {
    const frame = moveCorner(wholeFrame, 'bottom-right', -0.5, 0)
    const plan = planOutput(1000, 800, 0, frame)
    expect([plan.width, plan.height]).toEqual([500, 800])
  })

  it('stays a tenth of the photo wide and high when a handle moves further in', () => {
    const frame = moveCorner(wholeFrame, 'bottom-right', -5, -5)
    expect(frame.right - frame.left).toBeCloseTo(minFraction)
    expect(frame.bottom - frame.top).toBeCloseTo(minFraction)
    const again = moveCorner(frame, 'bottom-right', -0.5, -0.5)
    expect(again).toEqual(frame)
  })

  it('stays inside the photo when a handle is dragged out', () => {
    expect(moveCorner(wholeFrame, 'top-left', -0.3, -0.3)).toEqual(wholeFrame)
    const moved = moveFrame({ left: 0.2, top: 0.2, right: 0.6, bottom: 0.6 }, 2, -2)
    expect(moved.right).toBe(1)
    expect(moved.top).toBe(0)
    expect(makeHalf(moved, 1, 1).w).toBeCloseTo(0.4)
  })

  it('moves the left edge in by a tenth of the width on Shift+Right at the top left handle, and a hundredth without Shift', () => {
    expect(stepCorner(wholeFrame, 'top-left', 'ArrowRight', true).left).toBeCloseTo(0.1)
    expect(stepCorner(wholeFrame, 'top-left', 'ArrowRight', false).left).toBeCloseTo(0.01)
    expect(stepCorner(wholeFrame, 'bottom-right', 'ArrowLeft', false).right).toBeCloseTo(0.99)
    expect(stepCorner(wholeFrame, 'top-left', 'ArrowDown', true).top).toBeCloseTo(0.1)
  })
})

describe('turning the photo', () => {
  it('swaps width and height on an odd number of quarter turns', () => {
    expect(computeRotatedSize(720, 960, 0)).toEqual({ width: 720, height: 960 })
    expect(computeRotatedSize(720, 960, 3)).toEqual({ width: 960, height: 720 })
    expect(computeRotatedSize(720, 960, 2)).toEqual({ width: 720, height: 960 })
  })

  it('maps the whole photo to itself with no turn', () => {
    expect(computeSourceRect(400, 200, 0, wholeFrame)).toEqual({ x: 0, y: 0, width: 400, height: 200 })
  })

  it('maps the left half after one clockwise turn to the bottom of the source', () => {
    expect(computeSourceRect(400, 200, 1, { left: 0, top: 0, right: 0.5, bottom: 1 })).toEqual({ x: 0, y: 100, width: 400, height: 100 })
  })

  it('maps the left half after two clockwise turns to the right of the source', () => {
    expect(computeSourceRect(400, 200, 2, { left: 0, top: 0, right: 0.5, bottom: 1 })).toEqual({ x: 200, y: 0, width: 200, height: 200 })
  })

  it('maps the left half after three clockwise turns to the top of the source', () => {
    expect(computeSourceRect(400, 200, 3, { left: 0, top: 0, right: 0.5, bottom: 1 })).toEqual({ x: 0, y: 0, width: 400, height: 100 })
  })
})

describe('the new photo size', () => {
  it('scales 6000 by 3000 source pixels down to 4000 by 2000', () => {
    const plan = planOutput(6000, 3000, 0, wholeFrame)
    expect([plan.width, plan.height]).toEqual([4000, 2000])
    expect(maxSide).toBe(4000)
  })

  it('never scales up', () => {
    const plan = planOutput(960, 720, 0, wholeFrame)
    expect([plan.width, plan.height]).toEqual([960, 720])
  })

  it('is as wide as the turned photo: 720 by 960 turned left is 960 by 720', () => {
    const plan = planOutput(720, 960, 3, wholeFrame)
    expect([plan.width, plan.height]).toEqual([960, 720])
  })
})
