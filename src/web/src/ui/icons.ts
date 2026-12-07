export const appIcons = ['lucide:house', 'lucide:info'] as const

export type AppIconName = (typeof appIcons)[number]
