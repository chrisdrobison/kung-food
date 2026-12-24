import type { EaterFoodDetail } from '@/api'
import { joinWithAnd } from '@/features/text/joinWithAnd'

/** "Allergic to peanut and cashew" and "Does not eat mushroom", each null when no such food is kept. */
export function describeFoods(foods: readonly EaterFoodDetail[]): { allergies: string | null; avoids: string | null } {
  const describeKind = (lead: string, kind: EaterFoodDetail['kind']) => {
    const names = foods.filter((food) => food.kind === kind).map((food) => food.name.toLowerCase())
    return names.length > 0 ? `${lead} ${joinWithAnd(names)}` : null
  }
  return { allergies: describeKind('Allergic to', 'Allergy'), avoids: describeKind('Does not eat', 'Avoids') }
}
