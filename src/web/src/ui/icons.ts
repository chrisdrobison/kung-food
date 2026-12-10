export const appIcons = [
  'lucide:book-open',
  'lucide:calendar-days',
  'lucide:check',
  'lucide:grip-vertical',
  'lucide:house',
  'lucide:image',
  'lucide:info',
  'lucide:key-round',
  'lucide:list-checks',
  'lucide:log-out',
  'lucide:refrigerator',
  'lucide:search',
  'lucide:shopping-cart',
  'lucide:sparkles',
  'lucide:timer',
  'lucide:triangle-alert',
  'lucide:user-round',
  'lucide:volume-2',
  'lucide:volume-x',
  'lucide:x',
] as const

export type AppIconName = (typeof appIcons)[number]
