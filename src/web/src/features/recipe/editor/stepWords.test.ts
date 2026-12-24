import { describe, expect, it } from 'vitest'
import { placeNameInStep } from './stepWords'

const place = (text: string, name: string, taken: { start: number; length: number }[] = []) => {
  const placed = placeNameInStep(text, name, taken)
  return [placed.text, placed.text.slice(placed.start, placed.start + placed.length)]
}

describe('placing an ingredient in a step', () => {
  it('links the whole name where the step says it, as written', () => {
    expect(place('Add the Red Lentils and stir.', 'red lentils')).toEqual(['Add the Red Lentils and stir.', 'Red Lentils'])
  })

  it('links the last word when the step does not say the whole name', () => {
    expect(place('Add the lentils and stir.', 'red lentils')).toEqual(['Add the lentils and stir.', 'lentils'])
  })

  it.each([
    ['Chop the onion.', 'onions', 'onion'],
    ['Add the tomatoes.', 'tomato', 'tomatoes'],
    ['Beat the eggs.', 'egg', 'eggs'],
  ])('matches with or without a final s: %s', (text, name, linked) => {
    expect(place(text, name)).toEqual([text, linked])
  })

  it('takes whole words only', () => {
    expect(place('Boil the liquid.', 'oil')).toEqual(['Boil the liquid. (oil)', 'oil'])
  })

  it('does not link inside a link that is there', () => {
    expect(place('Warm the olive oil, then add oil.', 'oil', [{ start: 9, length: 9 }])).toEqual(['Warm the olive oil, then add oil.', 'oil'])
    expect(placeNameInStep('Warm the olive oil, then add oil.', 'oil', [{ start: 9, length: 9 }]).start).toBe(29)
  })

  it('writes a name the step does not have in brackets at the end', () => {
    expect(place('Simmer.  ', 'salt')).toEqual(['Simmer. (salt)', 'salt'])
  })

  it('is just the name in an empty step', () => {
    expect(place('', 'salt')).toEqual(['salt', 'salt'])
  })
})
