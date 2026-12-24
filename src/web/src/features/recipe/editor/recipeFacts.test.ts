import { describe, expect, it } from 'vitest'
import { createBlankFacts, checkFacts, buildFactsBody, toFactsFromImport, toFactsFromRecipe, listFilledNotes } from './recipeFacts'

const makeFacts = (over: Partial<ReturnType<typeof createBlankFacts>> = {}) => ({ ...createBlankFacts(), ...over })
const makeNote = (text: string) => ({ key: text, text })

const stored = { amount: { numerator: 6, denominator: 1 }, amountTo: { numerator: 8, denominator: 1 }, unit: null }

describe('checking the yield, times and notes', () => {
  it('finds nothing wrong with empty facts', () => {
    expect(checkFacts(createBlankFacts())).toEqual([])
  })

  it('names the field of a yield or a time it cannot read', () => {
    expect(checkFacts(makeFacts({ makes: '0 servings', prepMinutes: 'soon', totalMinutes: '0' })).map((p) => p.field)).toEqual(['yield', 'prepMinutes', 'totalMinutes'])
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
      buildFactsBody(makeFacts({ makes: '1 1/2 to 2 dozen', prepMinutes: '1 hr 15 min', totalMinutes: '90', notes: [makeNote(' Keeps. '), makeNote(' ')] })),
    ).toEqual({
      yield: { amount: { numerator: 3, denominator: 2 }, amountTo: { numerator: 2, denominator: 1 }, unit: 'dozen' },
      prepMinutes: 75,
      totalMinutes: 90,
      notes: ['Keeps.'],
    })
  })

  it('sends a stored yield back as it was while its words are left alone', () => {
    const facts = toFactsFromRecipe({ yield: stored })
    expect(facts.makes).toBe('6 to 8 servings')
    expect(buildFactsBody(facts).yield).toEqual(stored)
    expect(buildFactsBody({ ...facts, makes: '9 squares' }).yield).toEqual({ amount: { numerator: 9, denominator: 1 }, amountTo: null, unit: 'squares' })
    expect(buildFactsBody({ ...facts, makes: '' }).yield).toBeUndefined()
  })
})

describe('starting the editor from stored facts', () => {
  it('shows stored minutes in words', () => {
    const draft = toFactsFromRecipe({ prepMinutes: 75, notes: ['A'] })
    expect(draft.prepMinutes).toBe('1 hr 15 min')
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
    expect(draft.makes).toBe('4 to 6 servings')
    expect(draft.prepMinutes).toBe('10 min')
    expect(draft.cookMinutes).toBe('')
    expect(draft.notes.map((n) => n.text)).toEqual(['Keeps two days.'])
  })
})
