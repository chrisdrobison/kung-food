import { describe, expect, it } from 'vitest'
import { describePan, findPanInSteps, formatPanInput, readPan } from './panReader'

const typed: [string, string | null, string | null][] = [
  ['9', '9 in round', 'Round, 9 in across'],
  ['9 in', '9 in round', 'Round, 9 in across'],
  ['9"', '9 in round', 'Round, 9 in across'],
  ['9-inch', '9 in round', 'Round, 9 in across'],
  ['9 inches round', '9 in round', 'Round, 9 in across'],
  ['9.5 round', '9.5 in round', 'Round, 9.5 in across'],
  ['8 1/2 in round', '8.5 in round', 'Round, 8.5 in across'],
  ['23 cm', '23 cm round', 'Round, 23 cm across'],
  ['23 cm round', '23 cm round', 'Round, 23 cm across'],
  ['8 square', '8 in square', 'Square, 8 in'],
  ['8 in square', '8 in square', 'Square, 8 in'],
  ['20 cm square', '20 cm square', 'Square, 20 cm'],
  ['9x13', '9x13 in', 'Rectangle, 9 × 13 in'],
  ['9 x 13', '9x13 in', 'Rectangle, 9 × 13 in'],
  ['9×13', '9x13 in', 'Rectangle, 9 × 13 in'],
  ['9-by-13', '9x13 in', 'Rectangle, 9 × 13 in'],
  ['9 by 13', '9x13 in', 'Rectangle, 9 × 13 in'],
  ['9x13-inch', '9x13 in', 'Rectangle, 9 × 13 in'],
  ['9x13 inches', '9x13 in', 'Rectangle, 9 × 13 in'],
  ['9x13"', '9x13 in', 'Rectangle, 9 × 13 in'],
  ['23x33 cm', '23x33 cm', 'Rectangle, 23 × 33 cm'],
  ['8x8', '8 in square', 'Square, 8 in'],
  ['  9X13  ', '9x13 in', 'Rectangle, 9 × 13 in'],
  ['big', null, null],
  ['', null, null],
  ['0', null, null],
  ['0x13', null, null],
  ['-9', null, null],
  ['9x', null, null],
  ['9x13 round', null, null],
  ['9 round square', null, null],
  ['9 furlongs', null, null],
]

describe('reading a typed pan', () => {
  it.each(typed)('%j reads as %j, described %j', (input, canonical, description) => {
    const pan = readPan(input)

    expect(pan && formatPanInput(pan)).toBe(canonical)
    expect(pan && describePan(pan)).toBe(description)
  })

  it('reads its own canonical form back to the same pan', () => {
    for (const [, canonical] of typed) if (canonical) expect(formatPanInput(readPan(canonical)!)).toBe(canonical)
  })
})

const steps: [string, string[], string | null][] = [
  ['a round pan with its size', ['Grease a 9-inch round cake pan.'], '9 in round'],
  ['a rectangle', ['Heat the oven. Pour into a 9x13-inch baking dish.'], '9x13 in'],
  ['the first size when two are written', ['Use a 9x13-inch (23x33 cm) pan.'], '9x13 in'],
  ['a size in cm', ['Line a 23 cm springform pan.'], '23 cm round'],
  ['a square pan', ['Pour into an 8-inch square baking pan.'], '8 in square'],
  ['a spaced inch', ['Butter a 9 inch pie plate.'], '9 in round'],
  ['a skillet', ['Heat a 10-inch cast-iron skillet over medium.'], '10 in round'],
  ['a tin', ['Line a 20 cm round tin with paper.'], '20 cm round'],
  ['a loaf pan with a width', ['Grease a 9x5-inch loaf pan.'], '9x5 in'],
  ['the first match across steps', ['Preheat the oven.', 'Grease a 8-inch square pan.', 'Use a 9x13-inch pan next time.'], '8 in square'],
  ['a size that is not followed by a pan word', ['Cut into 2-inch squares.', 'Bake 25 minutes in the oven.'], null],
  ['a size in another sentence than the pan word', ['Roll to 9 inches. Place in a pan.'], null],
  ['no size at all', ['Grease a baking pan.'], null],
  ['a bundt pan', ['Grease a 10-inch bundt pan.'], null],
  ['a tube pan', ['Use a 10-inch tube pan.'], null],
  ['a ring mold pan', ['Use a 9-inch ring pan.'], null],
  ['a muffin tin', ['Fill a 12-cup muffin tin.'], null],
  ['a loaf pan with one number', ['Grease a 9-inch loaf pan.'], null],
  ['a size in cups', ['Use an 8-cup baking dish.'], null],
  ['a minutes count before a pan', ['Bake 25 minutes, then cool in the pan.'], null],
  ['a bundt first and a round after', ['Not a 10-inch bundt pan. Use a 9-inch round pan.'], '9 in round'],
  ['no steps', [], null],
]

describe('finding the pan in the steps', () => {
  it.each(steps)('%s', (_name, texts, canonical) => {
    const pan = findPanInSteps(texts)

    expect(pan && formatPanInput(pan)).toBe(canonical)
  })
})
