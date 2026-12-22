export const sectionTitle = 'Model budget per household'

export const sectionSentence = 'What each household may spend on AI a month, unless it has its own budget.'

export const infoLabel = 'About the model budget'

export const infoText = 'Keeps one household from running up your AI bill. At the budget its AI features stop until the 1st (UTC); everything else keeps working. The value saved here replaces Models:MonthlyCapUsd from the server configuration.'

export const fieldLabel = 'Monthly budget'

export const quotaTitle = 'Storage quota per household'

export const quotaSentence = 'What each household may store, unless it has its own quota.'

export const quotaInfoLabel = 'About the storage quota'

export const quotaInfoText =
  "Keeps one household from filling the server's storage. Photos, imported files and uploaded archives count. At the quota new photo, file and archive uploads are refused; other imports still work and nothing stored is removed. The value saved here replaces Storage:HouseholdQuotaMb from the server configuration."

export const quotaFieldLabel = 'Storage quota'

export const ceilingTitle = 'Model ceiling for the server'

export const ceilingSentence = 'The most every household together may spend on AI a month.'

export const ceilingInfoLabel = 'About the model ceiling'

export const ceilingInfoText = "Limits your total AI bill, however many households there are. At the ceiling AI features stop for everyone until the 1st (UTC). Leave it empty for no ceiling."

export const ceilingFieldLabel = 'Monthly ceiling'

/** The ceiling in a field: null when it is empty (no ceiling), undefined when it is not an amount. */
export const parseCeilingField = (field: string | number | null | undefined): number | null | undefined => {
  const trimmed = String(field ?? '').trim()
  if (trimmed === '') return null
  const amount = Number(trimmed)
  return Number.isNaN(amount) ? undefined : amount
}

export const noLimitLabel = 'No limit'

/** The whole megabytes in a field, or null when it is empty, not a whole number or outside 1 to 1,048,576. */
export const parseMegabytesField = (field: string | number | null | undefined) => {
  const trimmed = String(field ?? '').trim()
  const mb = Number(trimmed)
  return /^\d+$/.test(trimmed) && mb >= 1 && mb <= 1_048_576 ? mb : null
}

export const saveLabel = 'Save'

export const savedText = 'Saved.'

export const loadFailedText = 'Could not load the settings. Check your connection and reload.'
