import { formatDayWords } from '@/features/text/formatDayWords'

export const maxLength = 1000

export const tooLong = `A comment can be up to ${maxLength} characters.`

export const aboutComments = 'Everyone with this cookbook sees it, with your name.'

export const deleteQuestion = 'Delete this comment?'

export const deleteWarning = 'It goes for everyone who has this cookbook.'

export const added = 'Comment added.'

export const deleted = 'Comment deleted.'

export const formerMember = 'A former member'

/** What the server counts: line breaks as one character and nothing at either end. */
export const cleanComment = (typed: string) => typed.replace(/\r\n/g, '\n').trim()

export const isTooLong = (typed: string) => cleanComment(typed).length > maxLength

export const isBlank = (typed: string) => cleanComment(typed).length === 0

/** The line above a comment: who, from which household, and when. */
export const buildByline = (writerName: string | null | undefined, householdName: string | null | undefined, at: string, now: Date = new Date()) => ({
  name: writerName ?? formerMember,
  rest: [householdName, formatDayWords(at, now)].filter(Boolean).join(' · '),
})
