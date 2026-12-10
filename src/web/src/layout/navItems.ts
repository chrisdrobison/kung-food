import type { AppIconName } from '@/ui/icons'

interface NavItem {
  label: string
  to: string
  icon: AppIconName
  alsoUnder?: string[]
}

const recipes: NavItem = { label: 'Recipes', to: '/recipes', icon: 'lucide:book-open' }
const rest: NavItem[] = [
  { label: 'Plan', to: '/plan', icon: 'lucide:calendar-days' },
  { label: 'Pantry', to: '/pantry', icon: 'lucide:refrigerator' },
  { label: 'Shopping', to: '/shopping', icon: 'lucide:list-checks' },
]

export const sideNavItems: NavItem[] = [recipes, { label: 'Cookbooks', to: '/cookbooks', icon: 'lucide:library' }, ...rest]

// The bottom bar has no room for a sixth entry, so cookbooks sit under Recipes there.
export const tabNavItems: NavItem[] = [{ ...recipes, alsoUnder: ['/cookbooks'] }, ...rest]
