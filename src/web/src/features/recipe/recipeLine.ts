import { whenWords } from '@/features/cookLog/cookLog'
import { formatMinutes } from './servings'

/** The line under a recipe's name: its time and when it was last cooked, or whichever it has; empty when neither. */
export function recipeLine(minutes: number | undefined, lastCookedOn: string | undefined, today: string): string {
  const time = minutes === undefined ? '' : formatMinutes(Number(minutes))
  const cooked = lastCookedOn ? `cooked ${whenWords(lastCookedOn, today)}` : ''
  if (time && cooked) return `${time} · ${cooked}`
  return time || (cooked && cooked.charAt(0).toUpperCase() + cooked.slice(1))
}
