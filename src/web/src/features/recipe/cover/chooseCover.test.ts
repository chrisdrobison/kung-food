import { describe, expect, it } from 'vitest'
import { chooseCover } from './chooseCover'

const grounds = ['mushroom', 'fish', 'bowl', 'egg', 'cup']

describe('chooseCover', () => {
  it.each([
    ['Lemon olive oil cake', 'citrus'],
    ['Mushroom barley stew', 'mushroom'],
    ['Fish pie', 'fish'],
    ['CHICKEN soup', 'poultry'],
    ['Pâté on toast', 'loaf'],
    ['Crème brûlée tart', 'cake'],
    ['Three-bean chilli', 'bowl'],
    ['Cheese sandwiches', 'loaf'],
    ['Anchovies on greens', 'fish'],
    ['Oatmeal cookies', 'bowl'],
    ['Sticky ribs', 'meat'],
    ['Caesar salad', 'leaf'],
    ['Cacio e pepe spaghetti', 'noodles'],
    ['Eggs Benedict', 'egg'],
    ['Roast potatoes', 'root'],
    ['Iced coffee', 'cup'],
    ['Key-lime squares', 'citrus'],
    ['Grapefruit granita', 'citrus'],
  ])('draws %s as %s, from the first word that names a drawing', (title, drawing) => {
    expect(chooseCover(title)).toEqual({ drawing, colour: drawing })
  })

  it.each(['Eggplant parmigiana', 'Grandma’s favourite', 'Price of the casserole', 'Крупа', ''])('gives %s, which names nothing known, a plate or a pot', (title) => {
    const cover = chooseCover(title)
    expect(['plate', 'pot']).toContain(cover.drawing)
    expect(grounds).toContain(cover.colour)
  })

  it('always gives a title the same plate or pot, however it is cased or spaced', () => {
    expect(chooseCover('  GRANDMA’S Favourite ')).toEqual(chooseCover('Grandma’s favourite'))
  })

  it('spreads unknown titles over both drawings and all five grounds', () => {
    const covers = Array.from({ length: 200 }, (_, at) => chooseCover(`Dinner number ${at}`))
    expect(new Set(covers.map((cover) => cover.drawing))).toEqual(new Set(['plate', 'pot']))
    expect(new Set(covers.map((cover) => cover.colour))).toEqual(new Set(grounds))
  })
})
