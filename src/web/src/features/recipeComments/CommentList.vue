<script setup lang="ts">
import { ref } from 'vue'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import { buildByline, deleteQuestion, deleteWarning } from './recipeComments'
import type { CommentThreadState } from './useCommentThread'

/** The comments, each with who wrote it and when, and deleting one, which asks first. */
const props = defineProps<{
  thread: CommentThreadState
  /** Finds where focus goes when the last comment that can be deleted is gone. */
  findFallback: () => HTMLElement | null | undefined
}>()

const root = ref<HTMLElement | null>(null)
// The thread is one object for the life of this list, changed through its own state.
const state = props.thread

function focusAfterRemoval() {
  const at = state.removedAt
  if (at === null) return null
  const buttons = root.value?.querySelectorAll<HTMLElement>('[data-recipe-comment-delete]') ?? []
  return buttons[Math.min(at, buttons.length - 1)] ?? props.findFallback()
}
</script>

<template>
  <div ref="root">
    <p class="sr-only" role="status" aria-live="polite" data-recipe-comments-announcement>{{ state.announcement }}</p>
    <ul v-if="state.items && state.items.length > 0" class="space-y-5 py-3" data-recipe-comment-list>
      <li v-for="comment in state.items" :key="comment.id" class="flex items-start gap-3" data-recipe-comment>
        <AppAvatar :name="comment.writerName" />
        <div class="min-w-0 flex-1 [overflow-wrap:anywhere]">
          <p class="font-semibold" data-recipe-comment-writer>{{ buildByline(comment.writerName, comment.householdName, comment.writtenAt).name }}</p>
          <p class="text-sm text-ink-muted" data-recipe-comment-when>{{ buildByline(comment.writerName, comment.householdName, comment.writtenAt).rest }}</p>
          <p class="mt-1.5 whitespace-pre-line" data-recipe-comment-text>{{ comment.text }}</p>
        </div>
        <AppIconButton v-if="comment.canDelete" full icon="lucide:trash-2" label="Delete this comment" data-recipe-comment-delete @click="state.ask(comment)" />
      </li>
    </ul>

    <AppDialog v-model:open="state.askOpen" :title="deleteQuestion" :focus-after-close="focusAfterRemoval">
      <div class="space-y-3">
        <p>{{ deleteWarning }}</p>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="state.removing" @click="state.askOpen = false" />
        <AppButton variant="danger" label="Delete" :loading="state.removing" data-recipe-comment-confirm-delete @click="state.remove" />
      </template>
    </AppDialog>
  </div>
</template>
