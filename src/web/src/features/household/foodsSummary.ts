import type { EaterFoodDetail } from '@/api'

/** "Allergy: peanut, cashew · Does not eat: mushroom", or nothing when no food is kept. */
export function foodsSummary(foods: readonly EaterFoodDetail[]): string {
  const part = (label: string, kind: EaterFoodDetail['kind']) => {
    const names = foods.filter((food) => food.kind === kind).map((food) => food.name.toLowerCase())
    return names.length > 0 ? `${label}: ${names.join(', ')}` : ''
  }
  return [part('Allergy', 'Allergy'), part('Does not eat', 'Avoids')].filter(Boolean).join(' · ')
}
