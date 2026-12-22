import type { EaterFoodDetail } from '@/api'

/** "Allergy: peanut, cashew · Does not eat: mushroom", or nothing when no food is kept. */
export function summariseFoods(foods: readonly EaterFoodDetail[]): string {
  const formatFoodsOfKind = (label: string, kind: EaterFoodDetail['kind']) => {
    const names = foods.filter((food) => food.kind === kind).map((food) => food.name.toLowerCase())
    return names.length > 0 ? `${label}: ${names.join(', ')}` : ''
  }
  return [formatFoodsOfKind('Allergy', 'Allergy'), formatFoodsOfKind('Does not eat', 'Avoids')].filter(Boolean).join(' · ')
}
