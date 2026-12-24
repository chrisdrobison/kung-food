import { describe, expect, it } from 'vitest'
import type { ImportDraftDetail } from '@/api'
import { formatAiMethodSentence, formatUnsaidHeading, listLeftovers, listUnsaid } from './sourceFacts'

const makeDraft = (over: Partial<ImportDraftDetail> = {}) =>
  ({
    method: 'JsonLd',
    completeness: { hasName: true, hasIngredients: true, hasSteps: true, hasImage: false },
    ingredientGroups: [{ name: null, lines: [{ text: '1 egg' }, { text: '1 cup flour' }] }],
    yield: '4 servings',
    parsedYield: null,
    prepTimeSeconds: 600,
    cookTimeSeconds: 900,
    totalTimeSeconds: null,
    prepMinutes: 10,
    cookMinutes: 15,
    totalMinutes: null,
    ...over,
  }) as ImportDraftDetail

const bare = makeDraft({
  completeness: { hasName: false, hasIngredients: false, hasSteps: false, hasImage: false },
  ingredientGroups: [],
  yield: null,
  prepTimeSeconds: null,
  cookTimeSeconds: 0,
  prepMinutes: null,
  cookMinutes: null,
})

describe('what an import says about its source', () => {
  it('names each thing the source did not say, in order, and never the total', () => {
    expect(listUnsaid(bare)).toEqual(['Title', 'Ingredients', 'Instructions', 'How much it makes', 'Prep time', 'Cook time'])
    expect(listUnsaid(makeDraft())).toEqual([])
  })

  it('asks for more than one ingredient when there is only one', () => {
    const one = makeDraft({
      completeness: { hasName: true, hasIngredients: false, hasSteps: true, hasImage: false },
      ingredientGroups: [{ name: null, lines: [{ text: '1 egg' } as never] }],
    })

    expect(listUnsaid(one)).toEqual(['More than one ingredient'])
  })

  it('does not count a yield the editor read but the source gave no words for as missing', () => {
    expect(listUnsaid(makeDraft({ yield: null, parsedYield: { amount: { numerator: 4, denominator: 1 }, amountTo: null, unit: 'servings' } }))).toEqual([])
  })

  it.each(['PageText', 'PastedText', 'DocumentText', 'ImageRead', 'PaprikaFile'] as const)(
    'claims nothing about how much it makes or the times for a draft read as %s',
    (method) => {
      expect(listUnsaid({ ...bare, method })).toEqual(['Title', 'Ingredients', 'Instructions'])
    },
  )

  const tooLong = 'Enough for a very big pot, with plenty left over to freeze for another week'

  it.each(['JsonLd', 'Microdata', 'PaprikaFile'] as const)('keeps only the yield and the times that the editor could not take from %s', (method) => {
    expect(listLeftovers(makeDraft({ method, yield: tooLong, cookMinutes: null, totalTimeSeconds: 5400 }))).toEqual([
      { label: 'Yield', value: tooLong },
      { label: 'Cook time', value: '15 min' },
      { label: 'Total time', value: '1 h 30 min' },
    ])
    expect(listLeftovers(makeDraft({ method, parsedYield: { amount: { numerator: 4, denominator: 1 }, amountTo: null, unit: 'servings' } }))).toEqual([])
  })

  it.each(['PageText', 'PastedText', 'DocumentText', 'ImageRead'] as const)('has nothing left over from a draft read as %s', (method) => {
    expect(listLeftovers(makeDraft({ method, yield: tooLong, cookMinutes: null }))).toEqual([])
  })

  it('says how an AI-read draft was made only when no notice already says AI can be wrong', () => {
    const makeDraft = (method: ImportDraftDetail['method'], needsAiReview: boolean) => ({ method, needsAiReview }) as ImportDraftDetail

    expect(formatAiMethodSentence(makeDraft('ImageRead', false))).toBe('Read by AI from a scan or photo, so check it against your file.')
    expect(formatAiMethodSentence(makeDraft('PageText', false))).toBe("The page has no recipe data, so AI copied the recipe from the page's text.")
    expect(formatAiMethodSentence(makeDraft('ImageRead', true))).toBeNull()
    expect(formatAiMethodSentence(makeDraft('PageText', true))).toBeNull()
  })

  it('says nothing about a draft read without AI', () => {
    for (const method of ['JsonLd', 'Microdata', 'PastedText', 'DocumentText', 'PaprikaFile'] as const)
      expect(formatAiMethodSentence({ method, needsAiReview: false } as ImportDraftDetail)).toBeNull()
  })
})

describe('the heading over what a source lacks', () => {
  it.each([
    ['JsonLd', 'page', "The page didn't say"],
    ['Microdata', 'page', "The page didn't say"],
    ['PageText', 'page', 'Not found on the page'],
    ['PastedText', 'text', 'Not found in the text'],
    ['DocumentText', 'fileText', 'Not found in the file'],
    ['PaprikaFile', 'fileText', 'Not found in the file'],
    ['ImageRead', 'scan', 'Not found in the file'],
  ] as const)('for %s claims only what the app can know', (method, kind, heading) => {
    expect(formatUnsaidHeading(method, kind)).toBe(heading)
  })
})
