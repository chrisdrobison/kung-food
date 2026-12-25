<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
import AppTextarea from '@/ui/AppTextarea.vue'
import { aboutComments } from './recipeComments'
import type { CommentThreadState } from './useCommentThread'

/** The field for a new comment, who sees it, and Send. */
const props = defineProps<{ thread: CommentThreadState }>()
// The thread is one object for the life of this field, changed through its own state.
const state = props.thread
</script>

<template>
  <div class="w-full space-y-2.5" data-recipe-comment-composer>
    <AppTextarea v-model="state.text" label="Add a comment" :rows="2" :error="state.longProblem" />
    <div class="flex items-center gap-3">
      <p class="min-w-0 flex-1 text-sm text-ink-muted">{{ aboutComments }}</p>
      <AppButton label="Send" :disabled="state.cannotSend" :loading="state.sending" data-recipe-comment-send @click="state.send" />
    </div>
  </div>
</template>
