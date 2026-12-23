import { describe, expect, it } from 'vitest'
import type { RecipeListItem } from '@/api'
import { chooseTone, describeVerdict, isAwaitingVerdict, listPeople } from './verdicts'

const makeRecipe = (over: Partial<RecipeListItem> = {}): RecipeListItem => ({ id: 'r', title: 'r', createdAt: '2026-12-01T00:00:00Z', tags: [], ...over })
const makeVerdict = (eaterId: string, eaterName: string, cookedOn = '2026-12-01') => ({ eaterId, eaterName, verdict: 'Loved' as const, cookedOn })

describe('the people with a verdict', () => {
  it('are each listed once, by name', () => {
    const recipes = [makeRecipe({ verdicts: [makeVerdict('2', 'Sam'), makeVerdict('1', 'Robin')] }), makeRecipe({ verdicts: [makeVerdict('2', 'Sam')] })]
    expect(listPeople(recipes)).toEqual([
      { id: '1', name: 'Robin' },
      { id: '2', name: 'Sam' },
    ])
  })

  it('keep a colour by their place among the ids, going round after six', () => {
    const people = ['g', 'a', 'b', 'c', 'd', 'e', 'f'].map((id) => ({ id, name: id }))
    expect(['a', 'f', 'g'].map((id) => chooseTone(people, id))).toEqual([0, 5, 0])
  })

  it('are described with what they thought', () => {
    expect((['Loved', 'Liked', 'Tolerated', 'Refused'] as const).map((verdict) => describeVerdict('Sam', verdict))).toEqual([
      'Sam loved it',
      'Sam liked it',
      'Sam tolerated it',
      'Sam refused it',
    ])
  })
})

describe('asking how it was', () => {
  const today = '2026-12-16'
  it('is for a cook of the last 7 days that nobody gave a verdict on', () => {
    const asks = (lastCookedOn?: string, on?: string) =>
      isAwaitingVerdict(makeRecipe({ lastCookedOn, verdicts: on ? [makeVerdict('1', 'Sam', on)] : undefined }), today)
    expect([asks('2026-12-16'), asks('2026-12-09'), asks('2026-12-08'), asks(undefined)]).toEqual([true, true, false, false])
    expect(asks('2026-12-15', '2026-12-15')).toBe(false)
    expect(asks('2026-12-15', '2026-11-01')).toBe(true)
  })
})
