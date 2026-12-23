import type { CookLogVerdictKind, RecipeListItem } from '@/api'
import { toDayNumber } from '@/features/cookLog/cookLog'

export interface Person {
  id: string
  name: string
}

export const PERSON_TONES = 6

/** Everyone with a verdict on some recipe, by name. */
export function listPeople(recipes: readonly RecipeListItem[]): Person[] {
  const names = new Map(recipes.flatMap((recipe) => recipe.verdicts ?? []).map((verdict) => [verdict.eaterId, verdict.eaterName]))
  return [...names]
    .map(([id, name]) => ({ id, name }))
    .sort((a, b) => a.name.localeCompare(b.name, undefined, { sensitivity: 'base' }) || a.id.localeCompare(b.id))
}

/** A person's colour: their place among the people's ids, going round the colours. */
export const chooseTone = (people: readonly Person[], id: string) =>
  Math.max(0, people.map((person) => person.id).sort().indexOf(id)) % PERSON_TONES

const whatTheyDid: Record<CookLogVerdictKind, string> = { Loved: 'loved', Liked: 'liked', Tolerated: 'tolerated', Refused: 'refused' }

export const describeVerdict = (name: string, verdict: CookLogVerdictKind) => `${name} ${whatTheyDid[verdict]} it`

/** Whether the newest cook is at most 7 days old and nobody gave a verdict on it. */
export function isAwaitingVerdict({ lastCookedOn, verdicts }: RecipeListItem, today: string): boolean {
  if (!lastCookedOn) return false
  const days = toDayNumber(today) - toDayNumber(lastCookedOn)
  return days >= 0 && days <= 7 && !(verdicts ?? []).some((verdict) => verdict.cookedOn === lastCookedOn)
}
