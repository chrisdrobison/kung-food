import { describe, expect, it } from 'vitest'
import type { HouseholdSummary } from '@/api'
import { chooseHousehold } from './householdChoice'

const summary = (id: string, role: 'Owner' | 'Member', suspended = false): HouseholdSummary => ({ id, name: id, role, members: [], suspended })

describe('choosing the household to work in', () => {
  it('passes over a suspended chosen household for one that is not', () => {
    const list = [summary('a', 'Owner', true), summary('b', 'Owner')]

    expect(chooseHousehold(list, 'a', ['a', 'b']).id).toBe('b')
  })

  it('passes over a suspended household the account just joined', () => {
    const list = [summary('a', 'Owner'), summary('b', 'Member', true)]

    expect(chooseHousehold(list, 'a', ['a']).id).toBe('a')
    expect(chooseHousehold(list, null, null).id).toBe('a')
  })

  it('still names one when every household is suspended, so the app can say so', () => {
    const list = [summary('a', 'Owner', true), summary('b', 'Owner', true)]

    expect(chooseHousehold(list, 'b', ['a', 'b']).id).toBe('b')
  })
})
