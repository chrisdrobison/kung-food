import { describe, expect, it } from 'vitest'
import type { RecipeDetail, RecipeListItem } from '@/api'
import { household, soup, soupId } from '@/test/recipeFakes'
import { foldAccentsAndCase, searchKept } from './keptSearch'

const makeItem = (id: string, title: string): RecipeListItem => ({ id, title, createdAt: '2026-12-01T00:00:00Z', tags: [] })
const salsa: RecipeDetail = {
  ...soup,
  id: 'salsa',
  title: 'Salsa',
  ingredientGroups: [{ id: 'g', name: null, lines: [{ ...soup.ingredientGroups[0]!.lines[0]!, id: 'j', text: '2 jalapeño peppers' }] }],
}
const list = [makeItem('pie', 'Apple pie'), makeItem(soupId, 'Lentil soup'), makeItem('salsa', 'Salsa')]

describe('searching the recipes kept on the device', () => {
  it('folds case and accents', () => {
    expect(foldAccentsAndCase('Jalapeño')).toBe('jalapeno')
    expect(household).toBeDefined()
  })

  it('finds a recipe by its title, ignoring case, with no match line', () => {
    expect(searchKept(list, [], 'LENTIL')).toEqual([{ ...list[1], match: null }])
  })

  it('finds a recipe by an ingredient line, ignoring accents, and names the line', () => {
    expect(searchKept(list, [salsa], 'jalapeno')).toEqual([
      { ...list[2], match: { kind: 'Ingredient', text: '2 jalapeño peppers' } },
    ])
  })

  it('puts title matches before ingredient matches', () => {
    const found = searchKept(list, [soup, salsa], 'sal')
    expect(found.map((r) => r.title)).toEqual(['Salsa', 'Lentil soup'])
  })

  it('does not forgive a typo or know another form of a word', () => {
    expect(searchKept(list, [soup, salsa], 'lentl')).toEqual([])
    expect(searchKept(list, [soup, salsa], 'garlics')).toEqual([])
  })

  it('finds nothing for a blank search', () => {
    expect(searchKept(list, [soup], '   ')).toEqual([])
  })

  it('cannot match the ingredients of a recipe whose detail was never kept', () => {
    expect(searchKept(list, [], 'jalapeno')).toEqual([])
  })
})

describe('searching the kept recipes by tag', () => {
  const tagged = [
    { ...makeItem('pie', 'Apple pie'), tags: ['Dessert', 'Weeknight'] },
    { ...makeItem(soupId, 'Lentil soup'), tags: ['Weeknight', 'Vegetarian'] },
    { ...makeItem('salsa', 'Salsa'), tags: ['Vegetarian'] },
  ]

  it('lists, in list order, the recipes that have every tag when there are no words', () => {
    expect(searchKept(tagged, [], '', ['weeknight']).map((r) => r.title)).toEqual(['Apple pie', 'Lentil soup'])
    expect(searchKept(tagged, [], '', ['WEEKNIGHT', 'vegetarian']).map((r) => r.title)).toEqual(['Lentil soup'])
  })

  it('searches only within the tagged recipes', () => {
    expect(searchKept(tagged, [], 'sal', ['weeknight'])).toEqual([])
    expect(searchKept(tagged, [], 'lentil', ['weeknight']).map((r) => r.title)).toEqual(['Lentil soup'])
  })

  it('finds a recipe by a tag after the titles, and names the tag', () => {
    const found = searchKept(tagged, [], 'veg')
    expect(found).toEqual([
      { ...tagged[1], match: { kind: 'Tag', text: 'Vegetarian' } },
      { ...tagged[2], match: { kind: 'Tag', text: 'Vegetarian' } },
    ])
  })
})
