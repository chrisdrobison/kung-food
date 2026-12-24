import { describe, expect, it } from 'vitest'
import type { RecipeListItem } from '@/api'
import {
  type CookbookLayout,
  buildLayout,
  moveToSection,
  buildOrderRequest,
  findSectionId,
  findRecipeSpot,
  placeRecipeAt,
  findNeighbours,
  placeSectionAt,
} from './cookbookLayout'

const makeRecipe = (id: string) => ({ id, title: id.toUpperCase() }) as RecipeListItem
const [a, b, c] = ['a', 'b', 'c'].map(makeRecipe) as [RecipeListItem, RecipeListItem, RecipeListItem]

const soups = { id: 's1', name: 'Soups', recipeIds: ['b'] }
const bakes = { id: 's2', name: 'Bakes', recipeIds: [] }

describe('a cookbook layout', () => {
  it('puts the recipes that are in no section first and each section with its own, empty ones too', () => {
    const layout = buildLayout([a, b, c], [soups, bakes])
    expect(layout.loose.map((r) => r.id)).toEqual(['a', 'c'])
    expect(layout.sections.map((s) => [s.name, s.recipes.map((r) => r.id)])).toEqual([
      ['Soups', ['b']],
      ['Bakes', []],
    ])
  })

  it('is sent as the order: recipes in no section and each section with its recipes', () => {
    expect(buildOrderRequest(buildLayout([a, b, c], [soups, bakes]))).toEqual({
      recipeIds: ['a', 'c'],
      sections: [
        { id: 's1', recipeIds: ['b'] },
        { id: 's2', recipeIds: [] },
      ],
    })
  })

  it('moves a recipe to the end of a section, or out of every section, without changing the original', () => {
    const layout: CookbookLayout = buildLayout([a, b, c], [soups, bakes])
    const into = moveToSection(layout, 'a', 's1')!
    expect(buildOrderRequest(into)).toEqual({ recipeIds: ['c'], sections: [{ id: 's1', recipeIds: ['b', 'a'] }, { id: 's2', recipeIds: [] }] })
    expect(buildOrderRequest(moveToSection(into, 'b', null)!).recipeIds).toEqual(['c', 'b'])
    expect(layout.loose).toHaveLength(2)
    expect(moveToSection(layout, 'zzz', 's1')).toBeNull()
    expect(moveToSection(layout, 'a', 'nope')).toBeNull()
  })

  it('says which section holds a recipe', () => {
    const layout = buildLayout([a, b, c], [soups])
    expect(findSectionId(layout, 'b')?.name).toBe('Soups')
    expect(findSectionId(layout, 'a')).toBeNull()
  })
})

describe('a move made again after the cookbook changed', () => {
  const recipes = ['a', 'b', 'c', 'd', 'e'].map(makeRecipe)
  const build = (loose: string, soups = '') =>
    buildLayout(
      [...loose, ...soups].map((id) => recipes.find((recipe) => recipe.id === id)!),
      [{ id: 's1', name: 'Soups', recipeIds: [...soups] }],
    )
  const read = (layout: CookbookLayout | null) => layout && [layout.loose, layout.sections[0]!.recipes].map((list) => list.map((r) => r.id).join(''))
  /** Where `d` was put, out of Soups: in no section, between `b` and `c`. */
  const spot = findRecipeSpot(build('abc', 'd'), build('abdc'), 'd')

  it.each([
    ['after the nearest earlier neighbour still there', build('bcd'), ['bdc', '']],
    ['before the nearest later neighbour when no earlier one is', build('ecd'), ['edc', '']],
    ['last when it has no neighbour left', build('de'), ['ed', '']],
    ['in the list it was put in, wherever it is now', build('abc', 'd'), ['abdc', '']],
  ])('puts a recipe %s', (_, now, lists) => {
    expect(read(placeRecipeAt(now, 'd', spot))).toEqual(lists)
  })

  it('keeps a recipe moved within its list in whatever list holds it now', () => {
    const within = findRecipeSpot(build('abcd'), build('abdc'), 'd')

    expect(read(placeRecipeAt(build('a', 'cd'), 'd', within))).toEqual(['a', 'dc'])
  })

  it('no longer applies when the recipe or the list it was put in is gone', () => {
    expect(placeRecipeAt(build('abc'), 'd', spot)).toBeNull()
    expect(placeRecipeAt(build('abcd'), 'd', { ...spot, list: 'gone' })).toBeNull()
  })

  it('puts a section among the sections the same way', () => {
    const sections = (ids: string) => ({ loose: [], sections: [...ids].map((id) => ({ id, name: id, recipes: [] })) })
    const between = findNeighbours(sections('xzy').sections, 'z')

    expect(placeSectionAt(sections('zwy'), 'z', between)!.sections.map((s) => s.id)).toEqual(['w', 'z', 'y'])
    expect(placeSectionAt(sections('xy'), 'z', between)).toBeNull()
  })
})
