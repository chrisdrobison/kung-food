import { describe, expect, it } from 'vitest'
import type { PantryUseRowDetail } from '@/api'
import { formatAmountFieldText, buildUndoStockUpdate, chooseState, formatDetailLine, doesRowDiffer, buildStockUpdate, showsField, startDraft, getUnitLabel, isUnreadable } from './pantryUse'
import { makeFraction } from '@/test/recipeFakes'

const eggs: PantryUseRowDetail = {
  stockId: 'eggs',
  name: 'Egg',
  locationName: 'Fridge',
  before: { state: 'Have', amount: { quantity: makeFraction(12) }, useBy: '2026-12-20' },
  after: { state: 'Have', amount: { quantity: makeFraction(8) }, useBy: '2026-12-20' },
  used: { quantity: makeFraction(4) },
  estimate: false,
}

const flour: PantryUseRowDetail = {
  stockId: 'flour',
  name: 'Flour',
  locationName: 'Cupboard',
  before: { state: 'Have', amount: { quantity: makeFraction(1), unit: 'kg' } },
  after: { state: 'Have', amount: { quantity: makeFraction(763, 1000), unit: 'kg' } },
  used: { quantity: makeFraction(3, 25), unit: 'kg' },
  estimate: true,
}

const chicken: PantryUseRowDetail = {
  stockId: 'chicken',
  name: 'Chicken thigh',
  locationName: 'Freezer',
  before: { state: 'Have' },
  after: { state: 'Low' },
  estimate: false,
}

const lastEgg: PantryUseRowDetail = {
  ...eggs,
  stockId: 'last',
  before: { state: 'Low', amount: { quantity: makeFraction(2) } },
  after: { state: 'Out' },
}

describe('formatAmountFieldText', () => {
  it.each([
    [makeFraction(763, 1000), '0.763'],
    [makeFraction(8), '8'],
    [makeFraction(3, 2), '1.5'],
    [makeFraction(1, 8), '0.125'],
    [makeFraction(1, 20), '0.05'],
    [makeFraction(1, 3), '1/3'],
    [makeFraction(7, 6), '7/6'],
  ])('writes %j as %s', (amount, text) => {
    expect(formatAmountFieldText({ quantity: amount })).toBe(text)
  })

  it('is empty without an amount', () => {
    expect(formatAmountFieldText(undefined)).toBe('')
  })
})

describe('the muted line', () => {
  it('has the location, what it had and what was used', () => {
    expect(formatDetailLine(eggs)).toBe('Fridge · Had 12, used 4')
  })

  it('says "about" for an estimate and uses the amount\'s own unit', () => {
    expect(formatDetailLine(flour)).toBe('Cupboard · Had 1 kg, used about 120 g')
  })

  it('is the location alone when nothing was worked out', () => {
    expect(formatDetailLine(chicken)).toBe('Freezer')
  })
})

describe('a row as the member has it', () => {
  it('starts from what is proposed, with the field only for a stock with an amount', () => {
    expect(startDraft(flour).text).toBe('0.763')
    expect(showsField(startDraft(flour))).toBe(true)
    expect(showsField(startDraft(chicken))).toBe(false)
    expect(getUnitLabel(flour)).toBe('kg')
    expect(getUnitLabel(eggs)).toBe('')
  })

  it('differs from before when the proposal changes something and not when it does not', () => {
    expect(doesRowDiffer(startDraft(eggs))).toBe(true)
    expect(doesRowDiffer(startDraft(chicken))).toBe(true)
    expect(doesRowDiffer({ ...startDraft(eggs), text: '12' })).toBe(false)
  })

  it('does not differ when the proposal is the amount it already had', () => {
    const unchanged = { ...eggs, after: eggs.before }

    expect(doesRowDiffer(startDraft(unchanged))).toBe(false)
  })

  it('sends the chosen state with the typed amount and the day it had', () => {
    expect(buildStockUpdate({ ...startDraft(eggs), text: '7.5' })).toEqual({
      stockId: 'eggs',
      state: 'Have',
      amount: { quantity: makeFraction(15, 2) },
      useBy: '2026-12-20',
    })
  })

  it('sends out with no amount and no day', () => {
    expect(buildStockUpdate(chooseState(startDraft(eggs), 'Out'))).toEqual({ stockId: 'eggs', state: 'Out' })
    expect(showsField(chooseState(startDraft(eggs), 'Out'))).toBe(false)
  })

  it('brings the proposed amount back after out, or the amount before when out was proposed', () => {
    const typed = { ...startDraft(eggs), text: '5' }
    const again = chooseState(chooseState(typed, 'Out'), 'Low')
    const last = chooseState(chooseState(startDraft(lastEgg), 'Low'), 'Have')

    expect(again.text).toBe('8')
    expect(last.text).toBe('2')
    expect(showsField(last)).toBe(true)
  })

  it('keeps what was typed when moving between have and low', () => {
    expect(chooseState({ ...startDraft(eggs), text: '5' }, 'Low').text).toBe('5')
  })

  it('cannot be sent while the amount cannot be read', () => {
    const bad = { ...startDraft(eggs), text: 'lots' }

    expect(isUnreadable(bad)).toBe(true)
    expect(doesRowDiffer(bad)).toBe(true)
    expect(isUnreadable(chooseState(bad, 'Out'))).toBe(false)
  })

  it('is put back by the state, amount and day it had', () => {
    expect(buildUndoStockUpdate(eggs)).toEqual({ stockId: 'eggs', state: 'Have', amount: { quantity: makeFraction(12) }, useBy: '2026-12-20' })
    expect(buildUndoStockUpdate(chicken)).toEqual({ stockId: 'chicken', state: 'Have' })
  })
})
