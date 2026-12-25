import { useToast } from '@nuxt/ui/composables/useToast'

const ERROR_DURATION = 8000
const ACTION_DURATION = 8000
const WRAP = '[overflow-wrap:anywhere]'
const ACTION_CLASS = 'kf-hit min-h-(--kf-control-sm) px-(--kf-px) text-(length:--kf-control-sm-text)'

/** The toast offering to undo the last change; one for the whole app. */
let waiting: string | number | undefined

/** A short message that fades by itself. */
export function useAppToast() {
  const toast = useToast()

  const say = (title: string, action?: { label: string; run: () => void }) =>
    toast.add({
      title,
      actions: action ? [{ label: action.label, color: 'neutral', variant: 'outline', class: ACTION_CLASS, onClick: action.run }] : undefined,
      duration: action ? ACTION_DURATION : undefined,
      ui: { title: WRAP },
    }).id

  /** Tells of something that did not work: read out at once, and shown for longer. */
  const fail = (message: string, title?: string) =>
    toast.add({
      title: title ?? message,
      description: title ? message : undefined,
      color: 'error',
      icon: 'lucide:triangle-alert',
      type: 'foreground',
      duration: ERROR_DURATION,
      ui: { title: WRAP, description: `whitespace-pre-line ${WRAP}` },
    }).id

  /** Takes away the waiting offer to undo; given an offer's id, only if it is still that one. */
  function takeUndo(offer?: string | number) {
    if (offer !== undefined && offer !== waiting) return
    if (waiting !== undefined) toast.remove(waiting)
    waiting = undefined
  }

  /** Offers to undo a change, in place of the offer before it. `undo` answers with a sentence when it failed. */
  function offerUndo(words: string, undo: () => Promise<string | null | void> | void) {
    takeUndo()
    const id: string | number = say(words, {
      label: 'Undo',
      run: async () => {
        if (waiting !== id) return
        takeUndo()
        const problem = await undo()
        if (problem) fail(problem)
        else say('Undone.')
      },
    })
    waiting = id
    return id
  }

  return {
    say,
    fail,
    offerUndo,
    takeUndo,
    take: (id: string | number) => toast.remove(id),
    clear: () => toast.clear(),
  }
}
