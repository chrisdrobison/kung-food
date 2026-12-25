import { computed, nextTick, reactive, ref } from 'vue'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { toFailure } from '@/features/recipe/recipeSource'
import { useErrorToast } from '@/ui/useErrorToast'
import { added, deleted, isBlank, isTooLong, tooLong } from './recipeComments'
import type { CommentSource, RecipeCommentItem } from './recipeCommentsSource'

/** One recipe's comments as they are listed, what is being typed, and adding and deleting, whatever draws them. */
export function useCommentThread(source: () => CommentSource, initial: RecipeCommentItem[] | null = null) {
  const items = ref<RecipeCommentItem[] | null>(initial && [...initial])
  const text = ref('')
  const sending = ref(false)
  const sendProblem = ref<string | null>(null)
  useErrorToast(sendProblem)
  const removeProblem = ref<string | null>(null)
  useErrorToast(removeProblem)
  const announcement = ref('')
  const asking = ref<RecipeCommentItem | null>(null)
  const askOpen = ref(false)
  const beingRemoved = reactive(new Set<string>())
  /** Whether the comment the question is about is being deleted. */
  const removing = computed(() => !!asking.value && beingRemoved.has(asking.value.id))
  // The button that opened the question is gone once its comment is deleted.
  const removedAt = ref<number | null>(null)

  const longProblem = computed(() => (isTooLong(text.value) ? tooLong : undefined))
  const cannotSend = computed(() => isBlank(text.value) || isTooLong(text.value))

  async function announce(sentence: string) {
    announcement.value = ''
    await nextTick()
    announcement.value = sentence
  }

  async function send() {
    if (sending.value || cannotSend.value) return
    sending.value = true
    sendProblem.value = null
    const sent = text.value
    try {
      const comment = await source().send(sent)
      items.value = [...(items.value ?? []), comment]
      // What was typed while it was being sent stays.
      if (text.value.startsWith(sent)) text.value = text.value.slice(sent.length).trimStart()
      await announce(added)
    } catch (error) {
      sendProblem.value = getFailureMessage(toFailure(error))
    } finally {
      sending.value = false
    }
  }

  function ask(comment: RecipeCommentItem) {
    asking.value = comment
    removedAt.value = null
    removeProblem.value = null
    askOpen.value = true
  }

  async function remove() {
    const comment = asking.value
    if (!comment || removing.value || !items.value) return
    beingRemoved.add(comment.id)
    removeProblem.value = null
    try {
      await source().remove(comment.id)
      const at = items.value.filter((item) => item.canDelete).findIndex((item) => item.id === comment.id)
      items.value = items.value.filter((item) => item.id !== comment.id)
      // A question about another comment stays open.
      if (asking.value?.id === comment.id) {
        removedAt.value = at
        askOpen.value = false
      }
      await announce(deleted)
    } catch (error) {
      removeProblem.value = getFailureMessage(toFailure(error))
    } finally {
      beingRemoved.delete(comment.id)
    }
  }

  return reactive({ items, text, sending, announcement, askOpen, removing, removedAt, longProblem, cannotSend, send, ask, remove })
}

export type CommentThreadState = ReturnType<typeof useCommentThread>
