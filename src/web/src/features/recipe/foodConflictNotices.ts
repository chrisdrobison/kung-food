import type { FoodExclusionKind, RecipeFoodConflictDetail } from '@/api'

export interface FoodConflictNotice {
  key: string
  kind: FoodExclusionKind
  food: string
  text: string
}

const compareByName = (a: string, b: string) => a.localeCompare(b, undefined, { sensitivity: 'base' })

const formatEaterNames = (eaters: string[]) =>
  eaters.length <= 1 ? (eaters[0] ?? '') : `${eaters.slice(0, -1).join(', ')} and ${eaters[eaters.length - 1]}`

/** One notice for each food and kind, allergies first, naming its eaters in name order. */
export function buildFoodConflictNotices(conflicts: readonly RecipeFoodConflictDetail[]): FoodConflictNotice[] {
  const groups = new Map<string, RecipeFoodConflictDetail[]>()
  for (const conflict of conflicts) {
    const key = `${conflict.kind}:${conflict.food}`
    groups.set(key, [...(groups.get(key) ?? []), conflict])
  }
  return [...groups.entries()]
    .map(([key, members]) => ({ key, members, first: members[0]! }))
    .sort((a, b) => (a.first.kind === b.first.kind ? 0 : a.first.kind === 'Allergy' ? -1 : 1) || compareByName(a.first.foodName, b.first.foodName))
    .map(({ key, members, first }) => {
      const eaters = members.map((member) => member.eaterName).sort(compareByName)
      const many = eaters.length > 1
      const reason =
        first.kind === 'Allergy' ? `${many ? 'are' : 'is'} allergic` : `${many ? 'do' : 'does'} not eat it`
      return { key, kind: first.kind, food: first.food, text: `Contains ${first.foodName.toLowerCase()}: ${formatEaterNames(eaters)} ${reason}.` }
    })
}
