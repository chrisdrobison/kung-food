import { describe, expect, it } from 'vitest'
import { buildByline, cleanComment, formatCommentDay, isBlank, isTooLong, tooLong } from './recipeComments'

describe('the words and counts of a comment', () => {
  it('counts what the server counts: trimmed, a line break as one', () => {
    expect(cleanComment('  a\r\nb  ')).toBe('a\nb')
    expect(isBlank(' \r\n\t ')).toBe(true)
    expect(isTooLong('a'.repeat(1000))).toBe(false)
    expect(isTooLong('a'.repeat(1001))).toBe(true)
    expect(isTooLong(`  ${'a'.repeat(499)}\r\n${'b'.repeat(500)}  `)).toBe(false)
  })

  it('says the same sentence as the server', () => {
    expect(tooLong).toBe('A comment can be up to 1000 characters.')
  })

  it('gives the day in words, with the year only when it is not this year', () => {
    const now = new Date('2026-12-20T10:00:00Z')

    expect(formatCommentDay('2026-12-16T12:00:00Z', now)).toBe('16 December')
    expect(formatCommentDay('2025-03-02T12:00:00Z', now)).toBe('2 March 2025')
  })

  it('names the writer, then the household and the day, and says A former member when the writer is gone', () => {
    const now = new Date('2026-12-20T10:00:00Z')

    expect(buildByline('Robin', 'The Nguyens', '2026-12-16T12:00:00Z', now)).toEqual({ name: 'Robin', rest: 'The Nguyens · 16 December' })
    expect(buildByline(null, null, '2026-12-16T12:00:00Z', now)).toEqual({ name: 'A former member', rest: '16 December' })
  })
})
