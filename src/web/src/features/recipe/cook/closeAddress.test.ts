import { describe, expect, it } from 'vitest'
import { chooseCloseAddress } from './closeAddress'

describe('where closing cook mode leads', () => {
  it.each(['/', '/?welcome=1', '/plan', '/plan?week=2026-12-21'])('goes back to %s', (back) => {
    expect(chooseCloseAddress(back, '/recipes/1')).toBe(back)
  })

  it.each(['/recipes', '/recipes/1', '/shopping', '/planned', null, undefined, 4])('goes to the recipe from %s', (back) => {
    expect(chooseCloseAddress(back, '/recipes/1')).toBe('/recipes/1')
  })
})
