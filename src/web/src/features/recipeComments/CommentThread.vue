<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { failureMessage } from '@/features/cookbook/cookbookSource'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import { aboutComments, added, byline, deleted, deleteQuestion, deleteWarning, isBlank, isTooLong, tooLong } from './recipeComments'
import type { CommentSource, RecipeCommentItem } from './recipeCommentsSource'

const props = defineProps<{
  comments: RecipeCommentItem[]
  canComment: boolean
  source: CommentSource
  /** The element that names this thread: focus goes there when the last comment under it is deleted. */
  headingId: string
}>()

const items = ref<RecipeCommentItem[]>([...props.comments])
const text = ref('')
const sending = ref(false)
const sendProblem = ref<string | null>(null)
const announcement = ref('')
const asking = ref<RecipeCommentItem | null>(null)
const askOpen = ref(false)
const removing = ref(false)
const removeProblem = ref<string | null>(null)
const root = ref<HTMLElement | null>(null)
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
  try {
    items.value = [...items.value, await props.source.send(text.value)]
    text.value = ''
    await announce(added)
  } catch (error) {
    sendProblem.value = failureMessage(failureOf(error))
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

function focusAfterRemoval() {
  if (removedAt.value === null) return null
  const buttons = root.value?.querySelectorAll<HTMLElement>('[data-recipe-comment-delete]') ?? []
  return buttons[Math.min(removedAt.value, buttons.length - 1)] ?? document.getElementById(props.headingId)
}

async function remove() {
  const comment = asking.value
  if (!comment || removing.value) return
  removing.value = true
  removeProblem.value = null
  try {
    await props.source.remove(comment.id)
    removedAt.value = items.value.filter((item) => item.canDelete).findIndex((item) => item.id === comment.id)
    items.value = items.value.filter((item) => item.id !== comment.id)
    askOpen.value = false
    await announce(deleted)
  } catch (error) {
    removeProblem.value = failureMessage(failureOf(error))
  } finally {
    removing.value = false
  }
}
</script>

<template>
  <div ref="root" data-recipe-comments>
    <p class="sr-only" role="status" aria-live="polite" data-recipe-comments-announcement>{{ announcement }}</p>
    <ul v-if="items.length > 0" class="divide-y divide-line" data-recipe-comment-list>
      <li v-for="comment in items" :key="comment.id" class="flex items-start justify-between gap-2 py-3" data-recipe-comment>
        <div class="min-w-0">
          <p class="break-words">
            <span class="font-semibold" data-recipe-comment-writer>{{ byline(comment.writerName, comment.householdName, comment.writtenAt).name }}</span>
            <span class="text-ink-muted" data-recipe-comment-when> · {{ byline(comment.writerName, comment.householdName, comment.writtenAt).rest }}</span>
          </p>
          <p class="mt-1 break-words whitespace-pre-line" data-recipe-comment-text>{{ comment.text }}</p>
        </div>
        <AppIconButton v-if="comment.canDelete" icon="lucide:trash-2" label="Delete this comment" data-recipe-comment-delete @click="ask(comment)" />
      </li>
    </ul>

    <div v-if="canComment" class="mt-3 space-y-3" data-recipe-comment-composer>
      <AppTextarea v-model="text" label="Add a comment" :rows="3" :error="longProblem" />
      <AppAlert v-if="sendProblem" data-recipe-comment-problem>{{ sendProblem }}</AppAlert>
      <div class="flex items-center gap-1">
        <AppButton variant="secondary" label="Comment" :disabled="cannotSend" :loading="sending" data-recipe-comment-send @click="send" />
        <AppInfo label="About comments"><p>{{ aboutComments }}</p></AppInfo>
      </div>
    </div>

    <AppDialog v-model:open="askOpen" :title="deleteQuestion" :focus-after-close="focusAfterRemoval">
      <div class="space-y-3">
        <p>{{ deleteWarning }}</p>
        <AppAlert v-if="removeProblem">{{ removeProblem }}</AppAlert>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="removing" @click="askOpen = false" />
        <AppButton variant="danger" label="Delete" :loading="removing" data-recipe-comment-confirm-delete @click="remove" />
      </template>
    </AppDialog>
  </div>
</template>
