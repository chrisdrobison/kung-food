import { describe, expect, it } from 'vitest'
import { formatRecipeLine } from './recipeLine'

const today = '2026-12-15'

describe('the line under a recipe in a list', () => {
  it('joins the time and when it was cooked', () => {
    expect(formatRecipeLine(40, '2026-12-13', today)).toBe('40 min · cooked 2 days ago')
  })

  it('is only the time for a recipe never cooked', () => {
    expect(formatRecipeLine(90, undefined, today)).toBe('1 hr 30 min')
  })

  it('is only when it was cooked for a recipe with no time', () => {
    expect(formatRecipeLine(undefined, '2026-12-14', today)).toBe('Cooked yesterday')
  })

  it('says never cooked only where asked to', () => {
    expect(formatRecipeLine(60, undefined, today, true)).toBe('1 hr · never cooked')
    expect(formatRecipeLine(undefined, undefined, today, true)).toBe('Never cooked')
  })

  it('is empty for a recipe with neither', () => {
    expect(formatRecipeLine(undefined, undefined, today)).toBe('')
  })
})
