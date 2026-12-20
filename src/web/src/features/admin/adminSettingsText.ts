export const sectionTitle = 'Model budget per household'

export const sectionSentence = 'What each household may spend on AI a month, unless it has its own budget.'

export const infoLabel = 'About the model budget'

export const infoText = 'Starts from Models:MonthlyCapUsd. Once saved, this value wins, with no restart.'

export const fieldLabel = 'Monthly budget'

export const quotaTitle = 'Storage quota per household'

export const quotaSentence = 'What each household may store, unless it has its own quota.'

export const quotaInfoLabel = 'About the storage quota'

export const quotaInfoText =
  'Photos, imported files and uploaded archives count. At the quota new uploads are refused; nothing stored is removed. A saved value replaces Storage:HouseholdQuotaMb.'

export const quotaFieldLabel = 'Storage quota'

export const noLimitLabel = 'No limit'

/** The whole megabytes in a field, or null when it is empty, not a whole number or outside 1 to 1,048,576. */
export const megabytesOf = (field: string | number | null | undefined) => {
  const trimmed = String(field ?? '').trim()
  const mb = Number(trimmed)
  return /^\d+$/.test(trimmed) && mb >= 1 && mb <= 1_048_576 ? mb : null
}

export const saveLabel = 'Save'

export const savedText = 'Saved.'

export const loadFailedText = 'Could not load the settings. Check your connection and reload.'
