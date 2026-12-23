import type { RecipeFoodConflictDetail } from '@/api'

export interface ShortWarning {
  key: string
  allergy: boolean
  text: string
}

const compareNames = (a: string, b: string) => a.localeCompare(b, undefined, { sensitivity: 'base' })

/** "Casey: sesame": one line for each eater and kind, allergies first. */
export function listShortWarnings(conflicts: readonly RecipeFoodConflictDetail[]): ShortWarning[] {
  const lines = new Map<string, RecipeFoodConflictDetail[]>()
  for (const conflict of conflicts) {
    const key = `${conflict.kind}:${conflict.eaterName}`
    lines.set(key, [...(lines.get(key) ?? []), conflict])
  }
  return [...lines.entries()]
    .map(([key, members]) => ({
      key,
      allergy: members[0]!.kind === 'Allergy',
      text: `${members[0]!.eaterName}: ${members.map((member) => member.foodName.toLowerCase()).sort(compareNames).join(', ')}`,
    }))
    .sort((a, b) => Number(b.allergy) - Number(a.allergy) || compareNames(a.text, b.text))
}
