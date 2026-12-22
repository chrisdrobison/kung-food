import { describe, expect, it } from 'vitest'
import { filterMentionOptions, findMentionAt } from './mention'

describe('finding an @ to complete', () => {
  it('finds the @ before the caret and what was typed after it', () => {
    expect(findMentionAt('Whisk @fl', 9)).toEqual({ start: 6, end: 9, query: 'fl' })
    expect(findMentionAt('@', 1)).toEqual({ start: 0, end: 1, query: '' })
    expect(findMentionAt('Add @ now', 5)).toEqual({ start: 4, end: 5, query: '' })
  })

  it('finds nothing when the caret is past a space, or the @ is part of a word', () => {
    expect(findMentionAt('Whisk @fl ', 10)).toBeNull()
    expect(findMentionAt('mail me@example.com', 19)).toBeNull()
    expect(findMentionAt('Whisk', 5)).toBeNull()
  })

  it('finds the @ nearest the caret', () => {
    expect(findMentionAt('@a @b', 5)).toEqual({ start: 3, end: 5, query: 'b' })
  })
})

describe('filtering the lines to pick from', () => {
  const options = [
    { id: 'a', label: 'flour', detail: '1 cup flour' },
    { id: 'b', label: 'olive oil', detail: '2 tbsp olive oil' },
    { id: 'c', label: 'self-raising flour', detail: 'self-raising flour' },
  ]

  it('keeps everything for an empty query', () => {
    expect(filterMentionOptions(options, '')).toEqual(options)
  })

  it('matches the label or the line text, ignoring case, with the best matches first', () => {
    expect(filterMentionOptions(options, 'FLO').map((o) => o.id)).toEqual(['a', 'c'])
    expect(filterMentionOptions(options, 'tbsp').map((o) => o.id)).toEqual(['b'])
    expect(filterMentionOptions(options, 'nothing')).toEqual([])
  })
})
