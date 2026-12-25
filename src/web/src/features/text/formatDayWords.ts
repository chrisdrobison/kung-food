const countDays = (date: Date) => Date.UTC(date.getFullYear(), date.getMonth(), date.getDate()) / 86_400_000

/** The local day of a time as a reader says it: Today, Yesterday, a weekday within the last six days, else the date, with the year when it is not this one. */
export function formatDayWords(at: string, now: Date = new Date()): string {
  const when = new Date(at)
  const ago = countDays(now) - countDays(when)
  if (ago === 0) return 'Today'
  if (ago === 1) return 'Yesterday'
  if (ago > 1 && ago <= 6) return when.toLocaleDateString('en-GB', { weekday: 'long' })
  return when.toLocaleDateString('en-GB', { day: 'numeric', month: 'long', ...(when.getFullYear() === now.getFullYear() ? {} : { year: 'numeric' as const }) })
}
