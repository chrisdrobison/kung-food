import { describe, expect, it } from 'vitest'
import { buildBitmapAddress, decodeBlurhash, isBlurhash, buildPlaceholderAddress } from './blurhash'

// Both hashes were made by the C# encoder (pinned in tests/KungFood.Specs/RecipePhotos/PlanningPhotoVariants.cs).
const red = 'LfTI:j|cfQ|c|csUfQsUfQfQfQfQ'
const gradient = 'L?GdZ9b*bJo_HQbpfkbZGUj@jtbG'

const bytesOf = (address: string) => Uint8Array.from(atob(address.split(',')[1]!), (c) => c.charCodeAt(0))

describe('reading a blurhash made by the server', () => {
  it('recognises a hash by its length and characters', () => {
    expect(isBlurhash(red)).toBe(true)
    expect(isBlurhash(gradient)).toBe(true)
    expect(isBlurhash(red.slice(1))).toBe(false)
    expect(isBlurhash('LfTI:j|cfQ|c|csUfQsUfQfQfQf"')).toBe(false)
    expect(isBlurhash(null)).toBe(false)
    expect(isBlurhash('')).toBe(false)
  })

  it('paints a solid red as red', () => {
    const pixels = decodeBlurhash(red, 8, 8)
    expect(pixels.length).toBe(8 * 8 * 3)
    expect(pixels[0]).toBeGreaterThan(200)
    expect(pixels[1]).toBeLessThan(40)
    expect(pixels[2]).toBeLessThan(40)
  })

  it('keeps the shape of a gradient: blue grows to the right', () => {
    const pixels = decodeBlurhash(gradient, 16, 9)
    const blue = (x: number, y: number) => pixels[(y * 16 + x) * 3 + 2]!
    expect(blue(15, 4)).toBeGreaterThan(blue(0, 4))
  })
})

describe('the placeholder address', () => {
  it('is a bitmap whose size matches the photo shape', () => {
    const readImageSize = (address: string) => {
      const view = new DataView(bytesOf(address).buffer)
      return [view.getInt32(18, true), view.getInt32(22, true)]
    }
    const wide = buildPlaceholderAddress(red, 400, 200)!
    expect(wide.startsWith('data:image/bmp;base64,')).toBe(true)
    expect(readImageSize(wide)).toEqual([32, 16])
    expect(readImageSize(buildPlaceholderAddress(red, 200, 400)!)).toEqual([16, 32])
  })

  it('is null for a missing or damaged hash', () => {
    expect(buildPlaceholderAddress(null, 10, 10)).toBeNull()
    expect(buildPlaceholderAddress('nope', 10, 10)).toBeNull()
  })

  it('writes the rows bottom first with blue first', () => {
    const bytes = bytesOf(buildBitmapAddress(new Uint8Array([1, 2, 3, 4, 5, 6]), 1, 2))
    expect([...bytes.slice(54, 57)]).toEqual([6, 5, 4])
    expect([...bytes.slice(58, 61)]).toEqual([3, 2, 1])
  })
})
