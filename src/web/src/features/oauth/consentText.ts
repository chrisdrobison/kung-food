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
  'If you allow it, the app can use Kung Food as you, in one household. To stop it later, end the connection on your account page.',
  'It can always read your recipes, cookbooks, meal plan, shopping list and pantry, and who eats here, with their allergies and what they liked. It can change only what you leave ticked.',
]
