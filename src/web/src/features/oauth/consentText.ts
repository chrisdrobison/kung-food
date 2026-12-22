export const formatAskingTitle = (host: string) => `${host} wants to connect`
export const formatSelfGivenName = (name: string) => `It calls itself ${name}. Anyone can claim any name.`
export const formatReturnNotice = (host: string) => `After you answer, you go back to ${host}.`
export const loopbackWarning = 'You go back to this device only. Any program on it could be the one asking. Allow it only if you started this.'
export const householdLabel = 'Household'
export const permissionsLabel = 'What it may do'
export const allowLabel = 'Allow'
export const denyLabel = 'Deny'
export const notAccepted = 'This app cannot be connected.'
export const noRequest = 'This page opens from an app that asks to connect. Start from the app.'
export const aboutConsent = [
  'The app can use Kung Food as you, in the household you choose, until you remove it.',
  'Reading is always allowed. Anything it may change is ticked above; untick what you do not want.',
]
