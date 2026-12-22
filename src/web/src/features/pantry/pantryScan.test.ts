import { describe, expect, it } from 'vitest'
import type { PantryBarcodeLookupDetail } from '@/api'
import { ApiProblem } from '@/api'
import { describeLookupFailure, toScanResult, formatScanToast } from './pantryScan'

const makeLookup = (over: Partial<PantryBarcodeLookupDetail>): PantryBarcodeLookupDetail => ({ barcode: '5000157024671', source: 'none', food: null, productName: null, ...over })
const chickpeas = { foodId: 'canned-chickpea', name: 'Canned chickpea', stockedIn: null }

describe('toScanResult', () => {
  it('is the proposed food with where it is stocked and the product’s name', () => {
    const result = toScanResult(makeLookup({ source: 'openFoodFacts', food: { ...chickpeas, stockedIn: 'loc-1' }, productName: 'Chickpeas in water' }))

    expect(result).toEqual({ kind: 'food', food: { id: 'canned-chickpea', name: 'Canned chickpea' }, stockedIn: 'loc-1', productName: 'Chickpeas in water' })
  })

  it('has no product name for a food the household remembered', () => {
    expect(toScanResult(makeLookup({ source: 'household', food: chickpeas }))).toMatchObject({ kind: 'food', productName: null })
  })

  it('names the product Open Food Facts found when it matched no food', () => {
    expect(toScanResult(makeLookup({ source: 'openFoodFacts', productName: 'Zesty Pickle' }))).toEqual({
      kind: 'unmatched',
      productName: 'Zesty Pickle',
      message: 'Open Food Facts calls it “Zesty Pickle”. Choose the food it is.',
    })
  })

  it.each([makeLookup({ source: 'none' }), makeLookup({ source: 'openFoodFacts', productName: null })])('says nothing was found for %j', (answer) => {
    expect(toScanResult(answer)).toEqual({ kind: 'unknown', message: 'No product found for this barcode.' })
  })
})

describe('describeLookupFailure', () => {
  const problem = (type: string, detail: string, status: number) => new ApiProblem(status, { type: `urn:kungfood:problem:${type}`, title: 'x', status, detail })

  it('offers choosing a food when Open Food Facts could not be reached, with the server’s sentence', () => {
    const failure = describeLookupFailure(problem('barcode-lookup-unavailable', 'Open Food Facts could not be reached. Choose the food yourself.', 503))

    expect(failure).toEqual({ message: 'Open Food Facts could not be reached. Choose the food yourself.', canChoose: true })
  })

  it('shows an invalid barcode’s sentence and offers nothing to choose', () => {
    const failure = describeLookupFailure(problem('pantry-barcode-invalid', 'That is not a valid barcode number.', 400))

    expect(failure).toEqual({ message: 'That is not a valid barcode number.', canChoose: false })
  })

  it('says the pantry needs a connection when nothing answered', () => {
    expect(describeLookupFailure(new TypeError('Failed to fetch'))).toEqual({ message: 'The pantry needs a connection.', canChoose: false })
  })
})

describe('formatScanToast', () => {
  it('says which food is in which location', () => {
    expect(formatScanToast('Canned chickpea', 'Cupboard')).toBe('Canned chickpea is in Cupboard.')
  })
})
