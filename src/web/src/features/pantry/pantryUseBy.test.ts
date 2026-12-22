import { describe, expect, it } from 'vitest'
import { formatUseByWords } from './pantryUseBy'

const today = '2026-12-16'

describe('formatUseByWords', () => {
  it('says nothing when there is no date', () => {
    expect(formatUseByWords(undefined, today)).toBeNull()
    expect(formatUseByWords(null, today)).toBeNull()
  })

  it.each([
    ['2026-12-15', 'Use-by date was 15 Dec', 'bad'],
    ['2026-11-02', 'Use-by date was 2 Nov', 'bad'],
    ['2025-12-31', 'Use-by date was 31 Dec 2025', 'bad'],
    ['2026-12-16', 'Use by today', 'caution'],
    ['2026-12-17', 'Use by tomorrow', 'caution'],
    ['2026-12-18', 'Use by Friday', 'muted'],
    ['2026-12-22', 'Use by Tuesday', 'muted'],
    ['2026-12-23', 'Use by 23 Dec', 'muted'],
    ['2027-01-18', 'Use by 18 Jan 2027', 'muted'],
  ])('puts %s as "%s" in the %s tone', (date, text, tone) => {
    expect(formatUseByWords(date, today)).toEqual({ text, tone })
  })

  it('counts calendar days across a month and a year', () => {
    expect(formatUseByWords('2027-01-01', '2026-12-31')).toEqual({ text: 'Use by tomorrow', tone: 'caution' })
    expect(formatUseByWords('2027-01-02', '2026-12-31')).toEqual({ text: 'Use by Saturday', tone: 'muted' })
    expect(formatUseByWords('2026-12-31', '2027-01-01')).toEqual({ text: 'Use-by date was 31 Dec 2026', tone: 'bad' })
  })

  it('leaves a leap day as it is', () => {
    expect(formatUseByWords('2028-02-29', '2028-02-28')).toEqual({ text: 'Use by tomorrow', tone: 'caution' })
  })
})
