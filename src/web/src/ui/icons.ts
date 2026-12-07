export const appIcons = [
  'lucide:check',
  'lucide:house',
  'lucide:info',
  'lucide:shopping-cart',
  'lucide:triangle-alert',
] as const

export type AppIconName = (typeof appIcons)[number]
