<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useOnline } from '@/features/export/useOnline'
import CommentThread from './CommentThread.vue'
import { loadConversations, ownSource, type RecipeConversation } from './recipeCommentsSource'

const props = defineProps<{ recipeId: string; offline?: boolean }>()

const online = useOnline()
const blocked = computed(() => props.offline || !online.value)
const conversations = ref<RecipeConversation[]>([])

onMounted(async () => {
  if (blocked.value) return
  try {
    conversations.value = await loadConversations(props.recipeId)
  } catch {
    // A recipe that is not shared looks as it always did, so a failure to read says nothing.
  }
})
</script>

<template>
  <section v-if="!blocked && conversations.length > 0" class="mt-8 border-t border-line pt-4" aria-labelledby="recipe-comments-heading" data-recipe-conversations>
    <h2 id="recipe-comments-heading" tabindex="-1" class="text-lg font-semibold outline-none">Comments</h2>
    <div v-for="conversation in conversations" :key="conversation.cookbookId" class="mt-5" data-recipe-conversation>
      <h3 :id="`recipe-comments-${conversation.cookbookId}`" tabindex="-1" class="font-semibold break-words outline-none">{{ conversation.cookbookName }}</h3>
      <CommentThread :comments="conversation.comments" can-comment :source="ownSource(conversation.cookbookId, recipeId)" :heading-id="`recipe-comments-${conversation.cookbookId}`" />
    </div>
  </section>
</template>
