import type { AppIconName } from '@/ui/icons'

export const navItems: { label: string; to: string; icon: AppIconName }[] = [
  { label: 'Recipes', to: '/recipes', icon: 'lucide:book-open' },
  { label: 'Plan', to: '/plan', icon: 'lucide:calendar-days' },
  { label: 'Pantry', to: '/pantry', icon: 'lucide:refrigerator' },
  { label: 'List', to: '/list', icon: 'lucide:list-checks' },
]
