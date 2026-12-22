import { describe, expect, it } from 'vitest'
import { toAmountDraft, formatAmountText, parseAmount, unitChoices } from './pantryAmount'
import { makeFraction } from '@/test/recipeFakes'

describe('parseAmount', () => {
  it.each([
    ['2', 2, 1],
    ['1.5', 3, 2],
    ['1 1/2', 3, 2],
    ['3/4', 3, 4],
    [' 0.25 ', 1, 4],
  ])('reads %j as an exact fraction', (text, numerator, denominator) => {
    expect(parseAmount(text, 'kg')).toEqual({ quantity: makeFraction(numerator, denominator), unit: 'kg' })
  })

  it('leaves the unit out for a count', () => {
    expect(parseAmount('3', '')).toEqual({ quantity: makeFraction(3) })
  })

  it.each(['', '  ', 'lots', '0', '-1', '2 cups', '1-2', '1 apple', '1/0'])('refuses %j', (text) => {
    expect(parseAmount(text, '')).toBeNull()
  })

  it('refuses a unit the engine does not know', () => {
    expect(parseAmount('1', 'bucket')).toBeNull()
  })
})

describe('toAmountDraft', () => {
  it('turns a held amount back into editable text and unit', () => {
    expect(toAmountDraft({ quantity: makeFraction(3, 2), unit: 'kg' })).toEqual({ text: '3/2', unit: 'kg' })
    expect(parseAmount(toAmountDraft({ quantity: makeFraction(3, 2), unit: 'kg' }).text, 'kg')).toEqual({ quantity: makeFraction(3, 2), unit: 'kg' })
  })

  it('is empty for no amount', () => {
    expect(toAmountDraft(null)).toEqual({ text: '', unit: '' })
  })
})

describe('amountText', () => {
  it('shows a metric amount in its own unit', () => {
    expect(formatAmountText({ quantity: makeFraction(3, 2), unit: 'kg' })).toBe('1.5 kg')
  })

  it('shows a count without a unit', () => {
    expect(formatAmountText({ quantity: makeFraction(3) })).toBe('3')
  })

  it('is empty for no amount', () => {
    expect(formatAmountText(null)).toBe('')
    expect(formatAmountText(undefined)).toBe('')
  })
})

describe('listUnitChoices', () => {
  it('starts with no unit and has every engine unit once', () => {
    expect(unitChoices[0]).toEqual({ label: 'No unit', value: '' })
    expect(new Set(unitChoices.map((choice) => choice.value)).size).toBe(unitChoices.length)
  })
})
