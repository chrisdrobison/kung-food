export const appIcons = [
  'lucide:book-open',
  'lucide:calendar-days',
  'lucide:check',
  'lucide:house',
  'lucide:info',
  'lucide:key-round',
  'lucide:list-checks',
  'lucide:log-out',
  'lucide:refrigerator',
  'lucide:shopping-cart',
  'lucide:triangle-alert',
] as const

export type AppIconName = (typeof appIcons)[number]
