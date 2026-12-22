export const sectionTitle = 'Delete your account'

export const sectionText = 'What you made stays with your households.'

export const deleteAccountLabel = 'Delete account'

export const formatDeletionDialogTitle = (email: string | null) => (email === null ? 'Delete your account?' : `Delete ${email}?`)

export const describeWhatIsDeleted = (own: boolean) =>
  `${own ? 'Your' : 'Their'} sign-ins, access tokens and connections are deleted at once. This cannot be undone.`

export const describeAlsoDeletedHouseholds = (own: boolean, names: readonly string[]) =>
  names.length === 0 ? null : `Also deleted, since ${own ? 'you are' : 'they are'} the only member: ${names.join(', ')}.`

export const formatEmailFieldLabel = (email: string | null) => (email === null ? 'Type your email to confirm' : `Type ${email} to confirm`)

export const emailMatches = (typed: string, email: string) => typed.trim().toLowerCase() === email.toLowerCase()
