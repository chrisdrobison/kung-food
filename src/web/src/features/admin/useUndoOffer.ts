import { useAppToast } from '@/ui/useAppToast'

/** Offers to undo changes, and takes an offer away again only for what it was made for. */
export function useUndoOffer() {
  const toast = useAppToast()
  let offered: { targetId: string; toastId: string | number } | undefined

  function offerUndoFor(targetId: string, words: string, undo: () => Promise<string | null>) {
    offered = { targetId, toastId: toast.offerUndo(words, undo) }
  }

  function takeUndoFor(targetId: string) {
    if (offered?.targetId === targetId) toast.takeUndo(offered.toastId)
  }

  return { offerUndoFor, takeUndoFor }
}
