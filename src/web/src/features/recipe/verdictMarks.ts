import type { CookLogVerdictKind } from '@/api'
import type { AppIconName } from '@/ui/icons'

/** How each verdict is drawn: its icon and the colour of it. */
export const verdictMarks: Record<CookLogVerdictKind, { icon: AppIconName; ink: string }> = {
  Loved: { icon: 'lucide:heart', ink: 'text-primary [&_*]:fill-current' },
  Liked: { icon: 'lucide:thumbs-up', ink: 'text-primary' },
  Tolerated: { icon: 'lucide:meh', ink: 'text-tone-caution-ink' },
  Refused: { icon: 'lucide:thumbs-down', ink: 'text-tone-bad-ink' },
}
