import { formatDollars } from './adminAmountText'

export const pageName = 'Limits'

export const budgetTitle = 'AI per household'

export const budgetSentence = 'Each month, unless the household has its own amount.'

export const budgetInfoLabel = 'About the AI limit per household'

export const budgetInfoText =
  'Keeps one household from running up your AI bill. At the limit its AI features stop until the 1st (UTC); everything else keeps working. $0 turns AI off. The value saved here replaces Models:MonthlyCapUsd from the server configuration.'

export const storageTitle = 'Storage per household'

export const storageSentence = 'At the limit, new photos and files are refused.'

export const storageInfoLabel = 'About the storage limit'

export const storageInfoText =
  "Keeps one household from filling the server's storage. Photos, imported files and uploaded archives count. At the limit new photo, file and archive uploads are refused; other imports still work and nothing stored is removed. The value saved here replaces Storage:HouseholdQuotaMb from the server configuration."

export const ceilingTitle = 'AI for the whole server'

export const ceilingInfoLabel = 'About the AI limit for everyone'

export const ceilingInfoText =
  'Limits your total AI bill, however many households there are. Each month, at the limit AI features stop for everyone until the 1st (UTC). Leave it empty for no limit.'

export const formatSpentSoFar = (usd: number | string) => `${formatDollars(usd)} used so far this month.`

export const noLimitLabel = 'No limit'

export const saveLabel = 'Save'

export const savedText = 'Saved.'

export const loadFailedText = 'Could not load the limits. Check your connection and reload.'
