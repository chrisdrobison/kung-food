<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { getFailureMessage } from '@/features/cookbook/cookbookSource'
import { toFailure } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import CommentComposer from './CommentComposer.vue'
import CommentList from './CommentList.vue'
import { useCommentThread } from './useCommentThread'
import { loadSharedComments, createSharedCommentSource } from './recipeCommentsSource'

/** The comments of a shared recipe in a side panel. It stays on the page, so what is typed is still there when it opens again. */
const props = defineProps<{
  cookbookId: string
  recipeId: string
  canComment: boolean
  /** Where focus goes when the panel closes; return nothing to send it back to what opened the panel. */
  focusAfterClose?: () => Pick<HTMLElement, 'focus'> | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })
/** How many there are, once they are read. */
const emit = defineEmits<{ count: [count: number] }>()

const thread = useCommentThread(() => createSharedCommentSource(props.cookbookId, props.recipeId))
const problem = ref<string | null>(null)
const loading = ref(false)
const top = ref<HTMLElement | null>(null)
const count = computed(() => thread.items?.length)

watch(count, (now) => now !== undefined && emit('count', now))

async function load() {
  if (loading.value || thread.items) return
  loading.value = true
  problem.value = null
  try {
    thread.items = await loadSharedComments(props.cookbookId, props.recipeId)
  } catch (error) {
    problem.value = getFailureMessage(toFailure(error))
  } finally {
    loading.value = false
  }
}

watch(open, (now) => now && void load(), { immediate: true })

const findTop = () => top.value
</script>

<template>
  <AppSidePanel v-model:open="open" title="Comments" beside :focus-after-close="focusAfterClose">
    <div ref="top" tabindex="-1" class="outline-none" aria-label="Comments" role="group" data-recipe-comments data-recipe-comments-panel>
      <div v-if="problem" class="space-y-3">
        <AppAlert title="Could not load the comments">{{ problem }}</AppAlert>
        <AppButton variant="secondary" label="Try again" @click="load" />
      </div>
      <p v-else-if="!thread.items" class="text-ink-muted">Loading…</p>
      <template v-else>
        <p v-if="thread.items.length === 0" class="text-ink-muted">No comments yet.</p>
        <CommentList :thread="thread" :find-fallback="findTop" />
      </template>
    </div>
    <template v-if="canComment && thread.items" #foot>
      <CommentComposer :thread="thread" />
    </template>
  </AppSidePanel>
</template>
