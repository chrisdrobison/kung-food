import { describe, expect, it } from 'vitest'
import { findPressZoom, keepPointInPlace, zoomIn, zoomOut } from './zoomPicture'

describe('zooming a picture', () => {
  it('steps from the whole picture to twice and four times as wide, and back', () => {
    expect([zoomIn(1), zoomIn(2), zoomIn(4)]).toEqual([2, 4, 4])
    expect([zoomOut(4), zoomOut(2), zoomOut(1)]).toEqual([2, 1, 1])
  })

  it('zooms in on a press, and at the largest goes back to the whole picture', () => {
    expect([findPressZoom(1), findPressZoom(2), findPressZoom(4)]).toEqual([2, 4, 1])
  })

  it('keeps the pressed spot of the picture under the pointer', () => {
    const scroll = keepPointInPlace({ left: 40, top: 100 }, { x: 60, y: 20 }, { x: 60, y: 20 }, 2)

    expect(scroll).toEqual({ left: 140, top: 220 })
  })

  it('keeps the middle of what was in view in the middle of a frame that grew', () => {
    const scroll = keepPointInPlace({ left: 0, top: 0 }, { x: 150, y: 50 }, { x: 150, y: 100 }, 2)

    expect(scroll).toEqual({ left: 150, top: 0 })
  })
})
