import { describe, expect, it } from 'vitest'
import { markTextSegments, markWrittenLines } from './markedSource'

const listMarked = (segments: { text: string; marked: boolean }[]) => segments.filter((s) => s.marked).map((s) => s.text)

describe('marking the lines to check in what was written', () => {
  it('marks as many of the same words as are still to check', () => {
    expect(markWrittenLines(['salt', 'oil', 'salt'], ['salt'])).toEqual([true, false, false])
    expect(markWrittenLines(['salt', 'oil', 'salt'], ['salt', 'salt'])).toEqual([true, false, true])
    expect(markWrittenLines(['salt'], [])).toEqual([false])
  })

  it('marks a line inside running text whatever its spacing, and gives the text back unchanged', () => {
    const text = 'Stew\r\n\r\n- 2   cups\tstock\n- salt\n'
    const segments = markTextSegments(text, ['2 cups stock'])

    expect(listMarked(segments)).toEqual(['2   cups\tstock'])
    expect(segments.map((s) => s.text).join('')).toBe(text)
  })

  it('takes the line that is the whole of a line before the same words inside another', () => {
    const segments = markTextSegments('Beat 1 egg well.\n1 egg\n11 eggs', ['1 egg'])

    expect(segments.map((s) => s.text)).toEqual(['Beat 1 egg well.\n', '1 egg', '\n11 eggs'])
  })

  it('finds each line once, in any order, and leaves out one the text does not have', () => {
    const segments = markTextSegments('salt\nflour\nsalt (to taste)', ['flour', 'salt (to taste)', 'salt', 'sugar'])

    expect(listMarked(segments)).toEqual(['salt', 'flour', 'salt (to taste)'])
  })

  it('takes a line after a bullet with a no-break space as a whole line', () => {
    const segments = markTextSegments('Beat 1 egg well.\n•\u00a01 egg\u00a0\n', ['1 egg'])

    expect(segments.map((s) => s.text)).toEqual(['Beat 1 egg well.\n•\u00a0', '1 egg', '\u00a0\n'])
  })

  it('takes a numbered line as a whole line', () => {
    const segments = markTextSegments('Beat 1 egg well.\n2. 1 egg', ['1 egg'])

    expect(segments.map((s) => s.text)).toEqual(['Beat 1 egg well.\n2. ', '1 egg'])
  })

  it('does not take the start of a decimal amount for a list number', () => {
    const segments = markTextSegments('1.5 cups milk\n5 cups milk', ['5 cups milk'])

    expect(segments.map((s) => s.text)).toEqual(['1.5 cups milk\n', '5 cups milk'])
  })
})
