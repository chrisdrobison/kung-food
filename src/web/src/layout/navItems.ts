import type { AppIconName } from '@/ui/icons'

export const navItems: { label: string; to: string; icon: AppIconName; alsoUnder?: string[] }[] = [
  { label: 'Recipes', to: '/recipes', icon: 'lucide:book-open', alsoUnder: ['/cookbooks'] },
  { label: 'Plan', to: '/plan', icon: 'lucide:calendar-days' },
  { label: 'Pantry', to: '/pantry', icon: 'lucide:refrigerator' },
  { label: 'List', to: '/list', icon: 'lucide:list-checks' },
]
