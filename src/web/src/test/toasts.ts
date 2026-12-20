import { useAppToast } from '@/ui/appToast'

// Toasts are kept for the whole page, so a test starts with none left by the one before.
export const clearToasts = () => useAppToast().clear()
