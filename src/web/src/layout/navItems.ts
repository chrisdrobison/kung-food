import type { AppIconName } from '@/ui/icons'

interface NavItem {
  label: string
  to: string
  icon: AppIconName
}

const tonight: NavItem = { label: 'Tonight', to: '/tonight', icon: 'lucide:flame' }
const recipes: NavItem = { label: 'Recipes', to: '/recipes', icon: 'lucide:book-open' }
const cookbooks: NavItem = { label: 'Cookbooks', to: '/cookbooks', icon: 'lucide:library' }
const plan: NavItem = { label: 'Plan', to: '/plan', icon: 'lucide:calendar-days' }
const menus: NavItem = { label: 'Menus', to: '/menus', icon: 'lucide:utensils-crossed' }
const pantry: NavItem = { label: 'Pantry', to: '/pantry', icon: 'lucide:refrigerator' }
const shopping: NavItem = { label: 'Shopping', to: '/shopping', icon: 'lucide:list-checks' }

export const adminNavItem: NavItem = { label: 'Admin', to: '/admin', icon: 'lucide:shield' }
export const accountNavItem: NavItem = { label: 'Account', to: '/account', icon: 'lucide:user-round' }

export const sideNavItems: NavItem[] = [recipes, tonight, cookbooks, plan, menus, pantry, shopping]

export const tabNavItems: NavItem[] = [recipes, tonight, plan, shopping]

/** The places the bottom bar has no room for, which are under its More. */
export const moreNavItems: NavItem[] = [cookbooks, menus, pantry]
