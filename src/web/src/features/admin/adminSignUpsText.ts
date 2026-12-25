import type { SignUpChoice } from './adminSignUpsSource'

export const groupLabel = 'Who can create an account'

export const options: { label: string; value: SignUpChoice; description: string }[] = [
  { label: 'Invite only', value: 'inviteOnly', description: 'Only people you or a household owner invite.' },
  { label: 'Anyone', value: 'open', description: 'Anyone who opens this server.' },
]

export const infoLabel = 'About sign-ups'

export const infoText = 'Choose Invite only to keep strangers off your server. Household owners can still invite people into their own household, and you can make invites of your own below.'

export const formatSavedNotice = (mode: SignUpChoice) => (mode === 'inviteOnly' ? 'Sign-ups are invite only.' : 'Sign-ups are open.')

export const loadFailedText = 'Could not load the sign-up setting. Check your connection and reload.'
