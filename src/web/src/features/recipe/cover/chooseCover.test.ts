import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import { chooseCover } from './chooseCover'

interface Row {
  title: string
  drawing: string
  colour: string
}

const { rows } = JSON.parse(readFileSync(resolve(import.meta.dirname, '../../../../../fixtures/recipe-covers.json'), 'utf8')) as { rows: Row[] }

const grounds = ['mushroom', 'fish', 'bowl', 'egg', 'cup']

describe('chooseCover', () => {
  it.each(rows)('draws “$title” as $drawing in $colour, as the server does', ({ title, drawing, colour }) => {
    expect(chooseCover(title)).toEqual({ drawing, colour })
  })

  it('spreads unknown titles over both drawings and all five grounds', () => {
    const covers = Array.from({ length: 200 }, (_, at) => chooseCover(`Dinner number ${at}`))
    expect(new Set(covers.map((cover) => cover.drawing))).toEqual(new Set(['plate', 'pot']))
    expect(new Set(covers.map((cover) => cover.colour))).toEqual(new Set(grounds))
  })
})
