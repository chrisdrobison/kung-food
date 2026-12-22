import { describe, expect, it } from 'vitest'
import type { HouseholdDetail } from '@/api'
import { chooseHousehold } from './householdChoice'

const makeSummary = (id: string, role: 'Owner' | 'Member', suspended = false): HouseholdDetail => ({ id, name: id, role, members: [], suspended })

describe('choosing the household to work in', () => {
  it('passes over a suspended chosen household for one that is not', () => {
    const list = [makeSummary('a', 'Owner', true), makeSummary('b', 'Owner')]

    expect(chooseHousehold(list, 'a', ['a', 'b']).id).toBe('b')
  })

  it('passes over a suspended household the account just joined', () => {
    const list = [makeSummary('a', 'Owner'), makeSummary('b', 'Member', true)]

    expect(chooseHousehold(list, 'a', ['a']).id).toBe('a')
    expect(chooseHousehold(list, null, null).id).toBe('a')
  })

  it('still names one when every household is suspended, so the app can say so', () => {
    const list = [makeSummary('a', 'Owner', true), makeSummary('b', 'Owner', true)]

    expect(chooseHousehold(list, 'b', ['a', 'b']).id).toBe('b')
  })
})
