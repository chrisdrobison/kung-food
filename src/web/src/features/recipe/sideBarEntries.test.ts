import { describe, expect, it } from 'vitest'
import { formatEntryName, sortByMostUsed, pickTopEntries } from './sideBarEntries'

const entry = (name: string, count: number) => ({ name, count })
const seven = [entry('g', 1), entry('b', 4), entry('a', 4), entry('c', 3), entry('d', 2), entry('f', 1), entry('e', 1)]

describe('the entries a side bar shows', () => {
  it('puts the most recipes first and breaks ties by name', () => {
    expect(sortByMostUsed(seven).map((e) => e.name)).toEqual(['a', 'b', 'c', 'd', 'e', 'f', 'g'])
  })

  it('shows the first five', () => {
    expect(pickTopEntries(seven, () => false).map((e) => e.name)).toEqual(['a', 'b', 'c', 'd', 'e'])
  })

  it('shows a chosen entry beyond the five after them, in order', () => {
    expect(pickTopEntries(seven, (e) => e.name === 'g' || e.name === 'f').map((e) => e.name)).toEqual(['a', 'b', 'c', 'd', 'e', 'f', 'g'])
  })

  it('shows everything when there are five or fewer, and nothing when there is nothing', () => {
    expect(pickTopEntries(seven.slice(0, 3), () => false)).toHaveLength(3)
    expect(pickTopEntries([], () => false)).toEqual([])
  })

  it('compares names without regard to case', () => {
    expect(sortByMostUsed([entry('banana', 2), entry('Apple', 2)]).map((e) => e.name)).toEqual(['Apple', 'banana'])
  })

  it('names an entry with its count, singular for one', () => {
    expect(formatEntryName('dinner', 8)).toBe('dinner, 8 recipes')
    expect(formatEntryName('dinner', 1)).toBe('dinner, 1 recipe')
  })
})
