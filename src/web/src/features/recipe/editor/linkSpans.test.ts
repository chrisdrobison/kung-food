import { describe, expect, it } from 'vitest'
import { findEdit, relink, replaceMention, type LinkSpan } from './linkSpans'

const makeSpan = (lineKey: string, start: number, length: number): LinkSpan => ({ lineKey, start, length })

describe('the edit between two texts', () => {
  it('finds an insertion, a deletion and a replacement', () => {
    expect(findEdit('Whisk eggs', 'Whisk the eggs')).toEqual({ start: 6, removed: 0, inserted: 4 })
    expect(findEdit('Whisk the eggs', 'Whisk eggs')).toEqual({ start: 6, removed: 4, inserted: 0 })
    expect(findEdit('Whisk eggs', 'Whisk flour')).toEqual({ start: 6, removed: 4, inserted: 5 })
  })

  it('is null when nothing changed', () => {
    expect(findEdit('same', 'same')).toBeNull()
  })

  it('does not let the prefix and the suffix overlap when a repeated letter is typed', () => {
    expect(findEdit('aa', 'aaa')).toEqual({ start: 2, removed: 0, inserted: 1 })
    expect(findEdit('abab', 'ab')).toEqual({ start: 2, removed: 2, inserted: 0 })
  })

  it('treats a cut or a paste of any size as one edit', () => {
    expect(findEdit('one two three', 'one three')).toEqual({ start: 5, removed: 4, inserted: 0 })
    expect(findEdit('one', 'one two three')).toEqual({ start: 3, removed: 0, inserted: 10 })
  })
})

describe('keeping links right as the text changes', () => {
  const before = 'Whisk eggs and flour.'
  const links = [makeSpan('eggs', 6, 4), makeSpan('flour', 15, 5)]

  it('shifts a link when text is typed before it, and leaves the one before the edit alone', () => {
    expect(relink(links, before, 'Gently whisk eggs and flour.')).toEqual([makeSpan('eggs', 13, 4), makeSpan('flour', 22, 5)])
    expect(relink(links, before, 'Whisk eggs and flour, then rest.')).toEqual(links)
  })

  it('shifts links back when text before them is deleted', () => {
    expect(relink(links, before, 'eggs and flour.')).toEqual([makeSpan('eggs', 0, 4), makeSpan('flour', 9, 5)])
  })

  it('shifts a link whose start the edit touches only from the left', () => {
    expect(relink([makeSpan('eggs', 6, 4)], 'Whisk eggs', 'Whisk, eggs')).toEqual([makeSpan('eggs', 7, 4)])
  })

  it('keeps a link when text is typed right after it', () => {
    expect(relink([makeSpan('eggs', 6, 4)], 'Whisk eggs', 'Whisk eggs!')).toEqual([makeSpan('eggs', 6, 4)])
  })

  it('removes a link when a character inside it changes, and keeps the text', () => {
    const after = 'Whisk egs and flour.'
    expect(relink(links, before, after)).toEqual([makeSpan('flour', 14, 5)])
  })

  it('removes a link when text is inserted inside it', () => {
    expect(relink([makeSpan('eggs', 6, 4)], 'Whisk eggs', 'Whisk egXgs')).toEqual([])
  })

  it('removes a link when an edit overlaps its end or its start', () => {
    expect(relink([makeSpan('eggs', 6, 4)], 'Whisk eggs', 'Whisk egg')).toEqual([])
    expect(relink([makeSpan('eggs', 6, 4)], 'Whisk eggs', 'Whisk ggs')).toEqual([])
  })

  it('removes a link when a paste replaces text across it', () => {
    expect(relink(links, before, 'Mix.')).toEqual([])
  })

  it('removes only the links the edit touches', () => {
    expect(relink(links, before, 'Whisk eggs and meal.')).toEqual([makeSpan('eggs', 6, 4)])
  })

  it('returns the same links when the text did not change', () => {
    expect(relink(links, before, before)).toEqual(links)
  })

  it('handles a cut that spans the whole text', () => {
    expect(relink(links, before, '')).toEqual([])
  })
})

describe('picking a line', () => {
  it('replaces the @ and what was typed with the line, and links the inserted text', () => {
    const picked = replaceMention('Whisk @fl well', { start: 6, end: 9, query: 'fl' }, 'flour', [makeSpan('eggs', 0, 5)])
    expect(picked.text).toBe('Whisk flour well')
    expect(picked.caret).toBe(11)
    expect(picked.links).toEqual([makeSpan('eggs', 0, 5)])
    expect(picked.inserted).toEqual({ start: 6, length: 5 })
  })

  it('moves links after the @ and keeps the ones before it', () => {
    const picked = replaceMention('Whisk @f eggs', { start: 6, end: 8, query: 'f' }, 'flour', [makeSpan('eggs', 9, 4), makeSpan('w', 0, 5)])
    expect(picked.text).toBe('Whisk flour eggs')
    expect(picked.links).toEqual([makeSpan('w', 0, 5), makeSpan('eggs', 12, 4)])
  })
})
