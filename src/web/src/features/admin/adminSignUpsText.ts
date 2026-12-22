import type { SignUpChoice } from './adminSignUpsSource'

export const groupLabel = 'Who can create an account'

export const options: { label: string; value: SignUpChoice; description: string }[] = [
  { label: 'Anyone', value: 'open', description: 'Anyone who opens this server can create an account.' },
  { label: 'Invite only', value: 'inviteOnly', description: 'Only people with an invitation can create an account.' },
]

export const infoLabel = 'About sign-ups'

export const infoText = 'Choose Invite only to keep strangers off your server. Household owners can still invite people into their own household, and you can invite others with the sign-up invites below.'

export const formatSavedNotice = (mode: SignUpChoice) => (mode === 'inviteOnly' ? 'Sign-ups are invite only.' : 'Sign-ups are open.')

export const loadFailedText = 'Could not load the sign-up setting. Check your connection and reload.'
