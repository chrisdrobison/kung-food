import type { ProposalMealKind, ProposalPreferenceDetail, ProposalPreferenceRequest, WishConflictKind } from '@/api'
import { weekdayName } from './weekDates'

const counts = ['no', 'one', 'two', 'three', 'four', 'five', 'six', 'seven']
const count = (value: number) => counts[value] ?? String(value)
const capital = (text: string) => text.charAt(0).toUpperCase() + text.slice(1)

const kindWords = (meal: ProposalMealKind | null | undefined) => (meal?.tag ?? (meal?.meatless ? 'meatless' : meal?.group)?.toLowerCase() ?? '').toLowerCase()

/** One short phrase for a preference, such as "One soup night" or "Seafood on Friday". */
export function preferenceWords(preference: ProposalPreferenceDetail) {
  const kind = kindWords(preference.meal)
  const food = (preference.foodName ?? preference.foodId ?? '').toLowerCase()
  if (preference.kind === 'use-food') return `Use ${food}`
  if (preference.kind === 'avoid-food') return `No ${food}`
  if (preference.kind === 'day') return `${capital(kind)} on ${preference.day ? weekdayName(preference.day) : 'a day'}`
  const min = Number(preference.min) || 0
  const max = preference.max == null ? null : Number(preference.max)
  const nights = (value: number) => `${count(value)} ${kind} ${value === 1 ? 'night' : 'nights'}`
  if (max === 0) return `No ${kind}`
  if (max === null) return min === 1 ? capital(nights(1)) : `At least ${nights(min)}`
  if (max === min) return capital(nights(min))
  return min === 0 ? `At most ${nights(max)}` : `${capital(count(min))} to ${nights(max)}`
}

/** What to send back so the next answer keeps the same wishes; a day wish is dropped for a day that is no longer being chosen. */
export function preferencesToSend(preferences: ProposalPreferenceDetail[], choosing: string[]): ProposalPreferenceRequest[] {
  return preferences.flatMap((preference): ProposalPreferenceRequest[] => {
    if (preference.kind === 'day' && !(preference.day && choosing.includes(preference.day))) return []
    return [
      {
        kind: preference.kind,
        ...(preference.meal ? { meal: preference.meal } : {}),
        ...(preference.kind === 'nights' ? { min: Number(preference.min) || 0 } : {}),
        ...(preference.max != null ? { max: Number(preference.max) } : {}),
        ...(preference.day ? { day: preference.day } : {}),
        ...(preference.foodId ? { foodId: preference.foodId } : {}),
      },
    ]
  })
}

/** One short line for wishes that cannot all be met, naming them as the list does. */
export function conflictWords(kind: WishConflictKind, wishes: ProposalPreferenceDetail[]) {
  if (kind === 'too-many-nights') return 'These ask for more nights than the week has.'
  return `${wishes.map((wish) => `“${preferenceWords(wish)}”`).join(' and ')} disagree.`
}
