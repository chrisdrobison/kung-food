const formatDay = (date: Date, today: Date) =>
  date.toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: date.getFullYear() === today.getFullYear() ? undefined : 'numeric' })

const formatTime = (date: Date) => date.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' })

/** "today", "yesterday", "20 December", with the year when it is not this one. */
export function formatRelativeDay(at: string) {
  const date = new Date(at)
  const today = new Date()
  const yesterday = new Date(today.getFullYear(), today.getMonth(), today.getDate() - 1)
  if (date.toDateString() === today.toDateString()) return 'today'
  if (date.toDateString() === yesterday.toDateString()) return 'yesterday'
  return formatDay(date, today)
}

/** "20 December", with the year when it is not this one. */
export const formatShortDay = (at: string) => formatDay(new Date(at), new Date())

/** "14 December, 09:12", with the year when it is not this one. */
export const formatDayAndTime = (at: string) => `${formatShortDay(at)}, ${formatTime(new Date(at))}`

export const formatFullDay = (at: string) => new Date(at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' })

export function formatLastSignInInRow(at: string | null | undefined) {
  return at ? `Signed in ${formatRelativeDay(at)}` : 'Sign-in not recorded'
}

export function formatLastSignInInPanel(at: string | null | undefined) {
  if (!at) return 'Not recorded'
  const day = formatRelativeDay(at)
  return `${day.charAt(0).toUpperCase()}${day.slice(1)}, ${formatTime(new Date(at))}`
}
