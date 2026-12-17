import { describe, expect, it } from 'vitest'
import type { RecipeListItem } from '@/api'
import { type CookbookLayout, layoutOf, moveToSection, orderOf, sectionOf } from './cookbookLayout'

const recipe = (id: string) => ({ id, title: id.toUpperCase() }) as RecipeListItem
const [a, b, c] = ['a', 'b', 'c'].map(recipe) as [RecipeListItem, RecipeListItem, RecipeListItem]

const soups = { id: 's1', name: 'Soups', recipeIds: ['b'] }
const bakes = { id: 's2', name: 'Bakes', recipeIds: [] }

describe('a cookbook layout', () => {
  it('puts the recipes that are in no section first and each section with its own, empty ones too', () => {
    const layout = layoutOf([a, b, c], [soups, bakes])
    expect(layout.loose.map((r) => r.id)).toEqual(['a', 'c'])
    expect(layout.sections.map((s) => [s.name, s.recipes.map((r) => r.id)])).toEqual([
      ['Soups', ['b']],
      ['Bakes', []],
    ])
  })

  it('is sent as the order: recipes in no section and each section with its recipes', () => {
    expect(orderOf(layoutOf([a, b, c], [soups, bakes]))).toEqual({
      recipeIds: ['a', 'c'],
      sections: [
        { id: 's1', recipeIds: ['b'] },
        { id: 's2', recipeIds: [] },
      ],
    })
  })

  it('moves a recipe to the end of a section, or out of every section, without changing the original', () => {
    const layout: CookbookLayout = layoutOf([a, b, c], [soups, bakes])
    const into = moveToSection(layout, 'a', 's1')!
    expect(orderOf(into)).toEqual({ recipeIds: ['c'], sections: [{ id: 's1', recipeIds: ['b', 'a'] }, { id: 's2', recipeIds: [] }] })
    expect(orderOf(moveToSection(into, 'b', null)!).recipeIds).toEqual(['c', 'b'])
    expect(layout.loose).toHaveLength(2)
    expect(moveToSection(layout, 'zzz', 's1')).toBeNull()
    expect(moveToSection(layout, 'a', 'nope')).toBeNull()
  })

  it('says which section holds a recipe', () => {
    const layout = layoutOf([a, b, c], [soups])
    expect(sectionOf(layout, 'b')?.name).toBe('Soups')
    expect(sectionOf(layout, 'a')).toBeNull()
  })
})
