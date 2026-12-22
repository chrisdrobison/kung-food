import { describe, expect, it } from 'vitest'
import { createBlankFacts, checkFacts, buildFactsBody, toFactsFromImport, toFactsFromRecipe, listFilledNotes } from './recipeFacts'

const makeFacts = (over: Partial<ReturnType<typeof createBlankFacts>> = {}) => ({ ...createBlankFacts(), ...over })
const withYield = (amount: string, amountTo = '', unit = '') => makeFacts({ yield: { amount, amountTo, unit } })
const makeNote = (text: string) => ({ key: text, text })

describe('checking the yield, times and notes', () => {
  it('finds nothing wrong with empty facts', () => {
    expect(checkFacts(createBlankFacts())).toEqual([])
  })

  it('reads amounts as ingredient quantities are read', () => {
    expect(checkFacts(withYield('1 1/2', '2', 'dozen'))).toEqual([])
    expect(checkFacts(withYield('½'))).toEqual([])
  })

  it.each([['abc'], ['0'], ['-2'], ['4 to 6'], ['200000']])('refuses the amount %s and names the field', (amount) => {
    expect(checkFacts(withYield(amount)).map((p) => p.field)).toEqual(['yield.amount'])
  })

  it('refuses a "to" with no amount, and one that is not above the amount', () => {
    expect(checkFacts(withYield('', '6')).map((p) => p.field)).toEqual(['yield.amountTo'])
    expect(checkFacts(withYield('6', '6')).map((p) => p.field)).toEqual(['yield.amountTo'])
    expect(checkFacts(withYield('6', '4')).map((p) => p.field)).toEqual(['yield.amountTo'])
  })

  it('refuses words over 60 characters', () => {
    expect(checkFacts(withYield('', '', 'x'.repeat(61))).map((p) => p.field)).toEqual(['yield.unit'])
  })

  it.each([['0'], ['1.5'], ['abc'], ['10081'], ['-3']])('refuses the minutes %s', (minutes) => {
    expect(checkFacts(makeFacts({ prepMinutes: minutes })).map((p) => p.field)).toEqual(['prepMinutes'])
  })

  it('accepts the smallest and the largest minutes', () => {
    expect(checkFacts(makeFacts({ prepMinutes: '1', cookMinutes: '10080' }))).toEqual([])
  })

  it('refuses more than 20 notes and a note over 2000 characters, ignoring empty notes', () => {
    expect(checkFacts(makeFacts({ notes: Array.from({ length: 21 }, (_, i) => makeNote(`n${i}`)) })).map((p) => p.field)).toEqual(['notes'])
    expect(checkFacts(makeFacts({ notes: [...Array.from({ length: 20 }, (_, i) => makeNote(`n${i}`)), makeNote('  ')] }))).toEqual([])
    expect(checkFacts(makeFacts({ notes: [makeNote('x'.repeat(2001))] })).map((p) => p.field)).toEqual(['notes[0]'])
  })
})

describe('the body sent for facts', () => {
  it('leaves out what is empty', () => {
    expect(buildFactsBody(createBlankFacts())).toEqual({})
  })

  it('sends the exact yield, whole minutes and trimmed notes', () => {
    expect(
      buildFactsBody(makeFacts({ yield: { amount: '1 1/2', amountTo: '2', unit: ' dozen ' }, prepMinutes: '10', totalMinutes: '90', notes: [makeNote(' Keeps. '), makeNote(' ')] })),
    ).toEqual({
      yield: { amount: { numerator: 3, denominator: 2 }, amountTo: { numerator: 2, denominator: 1 }, unit: 'dozen' },
      prepMinutes: 10,
      totalMinutes: 90,
      notes: ['Keeps.'],
    })
  })

  it('sends a yield of words alone', () => {
    expect(buildFactsBody(withYield('', '', 'one pie')).yield).toEqual({ amount: null, amountTo: null, unit: 'one pie' })
  })
})

describe('starting the editor from stored facts', () => {
  it('shows a stored yield as typed text', () => {
    const draft = toFactsFromRecipe({ yield: { amount: { numerator: 3, denominator: 2 }, amountTo: null, unit: 'dozen' }, prepMinutes: 10, notes: ['A'] })
    expect(draft.yield).toEqual({ amount: '1 1/2', amountTo: '', unit: 'dozen' })
    expect(draft.prepMinutes).toBe('10')
    expect(listFilledNotes(draft.notes).map((n) => n.text)).toEqual(['A'])
  })

  it('starts empty for a recipe cached before these existed', () => {
    expect(toFactsFromRecipe({})).toEqual(createBlankFacts())
  })

  it('starts the review from the structured yield, times and notes of an import draft', () => {
    const draft = toFactsFromImport({
      parsedYield: { amount: { numerator: 4, denominator: 1 }, amountTo: { numerator: 6, denominator: 1 }, unit: 'servings' },
      prepMinutes: 10,
      cookMinutes: null,
      notes: ['Keeps two days.'],
    })
    expect(draft.yield).toEqual({ amount: '4', amountTo: '6', unit: 'servings' })
    expect(draft.prepMinutes).toBe('10')
    expect(draft.cookMinutes).toBe('')
    expect(draft.notes.map((n) => n.text)).toEqual(['Keeps two days.'])
  })
})
