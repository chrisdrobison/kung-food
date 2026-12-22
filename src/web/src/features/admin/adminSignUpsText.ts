import type { SignUpChoice } from './adminSignUpsSource'

export const groupLabel = 'Who can create an account'

export const options: { label: string; value: SignUpChoice; description: string }[] = [
  { label: 'Anyone', value: 'open', description: 'Anyone who opens this server can create an account.' },
  { label: 'Invite only', value: 'inviteOnly', description: 'Only people with an invitation can create an account.' },
]

export const infoLabel = 'About sign-ups'

export const infoText = 'Household invitations still work when sign-ups are invite only. Owners can add their own people.'

export const formatSavedNotice = (mode: SignUpChoice) => (mode === 'inviteOnly' ? 'Sign-ups are invite only.' : 'Sign-ups are open.')

export const loadFailedText = 'Could not load the sign-up setting. Check your connection and reload.'
