import { describe, expect, it } from 'vitest'
import type { RecipeListItem } from '@/api'
import { formatListStatus } from './listStatus'
import { addNotice, addTags, cleanTag, countTags, hasEveryTag, renameTagIn, suggestTags, buildTagKey, getTagNameRefusal, parseTagsFromAddress } from './tags'

const makeItem = (id: string, createdAt: string, tags: string[]): RecipeListItem => ({ id, title: id, createdAt, tags })

describe('a tag', () => {
  it('is the same tag whatever its capitals, accents or spacing', () => {
    expect(buildTagKey('  Jalapeño  Night ')).toBe('jalapeno night')
    expect(buildTagKey('JALAPENO night')).toBe(buildTagKey('Jalapeño Night'))
    expect(cleanTag('a\tb\n c')).toBe('a b c')
  })

  it('splits at commas and line breaks and says what it left out', () => {
    const result = addTags(['Weeknight'], 'quick, WEEKNIGHT, , soup\nvegetarian')
    expect(result.tags).toEqual(['Weeknight', 'quick', 'soup', 'vegetarian'])
    expect(result.repeated).toEqual(['WEEKNIGHT'])
    expect(addNotice(result)).toBe('"WEEKNIGHT" is already a tag.')
  })

  it('names what was added when nothing was refused', () => {
    expect(addNotice(addTags([], 'a, b, c'))).toBe('Added tags a, b and c.')
    expect(addNotice(addTags([], 'one'))).toBe('Added tag one.')
  })

  it('refuses a label over 40 characters and a 21st tag', () => {
    expect(addTags([], 'x'.repeat(41)).tooLong).toHaveLength(1)
    const full = Array.from({ length: 20 }, (_, at) => `t${at}`)
    const over = addTags(full, 'extra')
    expect(over.tags).toHaveLength(20)
    expect(addNotice(over)).toBe('A recipe can have 20 tags.')
  })
})

describe('suggesting the household tags', () => {
  const household = [
    { label: 'Weeknight', count: 5 },
    { label: 'Vegetarian', count: 4 },
    { label: 'Make-ahead', count: 3 },
    { label: 'Café', count: 2 },
  ]

  it('puts the ones that start with the text first, then the ones that contain it, ignoring case and accents', () => {
    expect(suggestTags(household, 'e', [])).toEqual(['Weeknight', 'Vegetarian', 'Make-ahead', 'Café'])
    expect(suggestTags(household, 'ET', [])).toEqual(['Vegetarian'])
    expect(suggestTags(household, 'c', [])).toEqual(['Café'])
    expect(suggestTags([{ label: 'Make-ahead', count: 1 }, { label: 'Ahead', count: 1 }], 'ahe', [])).toEqual(['Ahead', 'Make-ahead'])
  })

  it('leaves out tags the recipe has and suggests nothing for empty text', () => {
    expect(suggestTags(household, 'we', ['weeknight'])).toEqual([])
    expect(suggestTags(household, '  ', [])).toEqual([])
    expect(suggestTags(household, 'cafe', [])).toEqual(['Café'])
  })

  it('offers at most eight', () => {
    const many = Array.from({ length: 12 }, (_, at) => ({ label: `tag ${at}`, count: 1 }))
    expect(suggestTags(many, 'tag', [])).toHaveLength(8)
  })
})

describe('the tags kept on the device', () => {
  const list = [makeItem('a', '2026-01-01', ['Soup', 'Quick']), makeItem('b', '2026-02-01', ['soup']), makeItem('c', '2026-03-01', ['Quick', 'Soup'])]

  it('are counted most used first, in the spelling of the newest recipe', () => {
    expect(countTags(list)).toEqual([
      { label: 'Soup', count: 3 },
      { label: 'Quick', count: 2 },
    ])
    expect(countTags([makeItem('a', '2026-01-01', ['soup']), makeItem('b', '2026-02-01', ['Soup'])])[0]!.label).toBe('Soup')
  })

  it('are matched by all of the keys', () => {
    expect(hasEveryTag(['Soup', 'Quick'], ['soup', 'quick'])).toBe(true)
    expect(hasEveryTag(['Soup'], ['soup', 'quick'])).toBe(false)
    expect(hasEveryTag(undefined, ['soup'])).toBe(false)
  })
})

describe('the tags in the address', () => {
  it('are cleaned, without repeats, and at most ten', () => {
    expect(parseTagsFromAddress(['a', 'A', ' b ', ''])).toEqual(['a', 'b'])
    expect(parseTagsFromAddress('solo')).toEqual(['solo'])
    expect(parseTagsFromAddress(undefined)).toEqual([])
    expect(parseTagsFromAddress(Array.from({ length: 14 }, (_, at) => `t${at}`))).toHaveLength(10)
  })
})

describe('what the list says it is showing', () => {
  it.each([
    [{ term: '', tags: ['weeknight'], count: 3 }, '3 recipes tagged weeknight.'],
    [{ term: '', tags: ['weeknight'], count: 1 }, '1 recipe tagged weeknight.'],
    [{ term: '', tags: ['weeknight', 'vegetarian'], count: 0 }, 'No recipes tagged weeknight and vegetarian.'],
    [{ term: 'lentl', tags: ['weeknight', 'vegetarian'], count: 2 }, '2 recipes match "lentl" tagged weeknight and vegetarian.'],
    [{ term: 'lentl', tags: [], count: 1 }, '1 recipe matches "lentl".'],
    [{ term: 'lentl', tags: ['soup'], count: 0 }, 'No recipes match "lentl" tagged soup.'],
    [{ term: '', tags: ['a', 'b', 'c'], count: 2 }, '2 recipes tagged a, b and c.'],
    [{ term: '', tags: [], count: 1, cookbook: 'Sundays' }, '1 recipe in the cookbook Sundays.'],
    [{ term: 'soup', tags: ['quick'], count: 0, cookbook: 'Sundays' }, 'No recipes match "soup" tagged quick in the cookbook Sundays.'],
  ])('says it for %j', (input, words) => {
    expect(formatListStatus(input)).toBe(words)
  })
})

describe('renaming a tag', () => {
  it('puts the new label where the old one was', () => {
    expect(renameTagIn(['quick', 'Weeknight', 'spicy'], buildTagKey('weeknight'), 'Dinner')).toEqual(['quick', 'Dinner', 'spicy'])
  })

  it('leaves one tag, with its own spelling, when the recipe has the new one already', () => {
    expect(renameTagIn(['Weeknight', 'quick', 'supper'], buildTagKey('weeknight'), 'Supper')).toEqual(['quick', 'supper'])
  })

  it('changes only the spelling when the key stays the same', () => {
    expect(renameTagIn(['quick', 'dinner'], buildTagKey('dinner'), 'Dinner')).toEqual(['quick', 'Dinner'])
  })

  it('leaves a recipe without the tag alone', () => {
    expect(renameTagIn(['quick'], buildTagKey('dinner'), 'supper')).toEqual(['quick'])
    expect(renameTagIn(undefined, buildTagKey('dinner'), 'supper')).toEqual([])
  })

  it('refuses a name that is blank, over 40 characters or has a comma, in words', () => {
    expect(getTagNameRefusal('  ')).toBe('Give the tag a name.')
    expect(getTagNameRefusal('x'.repeat(41))).toBe('A tag can be 40 characters or fewer.')
    expect(getTagNameRefusal('a, b')).toBe('A tag cannot have a comma.')
    expect(getTagNameRefusal('Dinner')).toBeNull()
  })
})
