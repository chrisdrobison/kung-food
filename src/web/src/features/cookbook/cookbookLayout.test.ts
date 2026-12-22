import { describe, expect, it } from 'vitest'
import type { RecipeListItem } from '@/api'
import { type CookbookLayout, buildLayout, moveToSection, buildOrderRequest, findSectionId } from './cookbookLayout'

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
