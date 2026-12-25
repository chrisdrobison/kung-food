import { describe, expect, it } from 'vitest'
import { buildByline, cleanComment, isBlank, isTooLong, tooLong } from './recipeComments'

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

  it('names the writer, then the household and the day, and says A former member when the writer is gone', () => {
    const now = new Date(2026, 11, 20, 10)

    expect(buildByline('Robin', 'The Nguyens', new Date(2026, 11, 16, 12).toISOString(), now)).toEqual({ name: 'Robin', rest: 'The Nguyens · Wednesday' })
    expect(buildByline(null, null, new Date(2026, 11, 16, 12).toISOString(), now)).toEqual({ name: 'A former member', rest: 'Wednesday' })
  })
})
