<script setup lang="ts">
import { computed, nextTick, onMounted, ref } from 'vue'
import AppTagInput from '@/ui/AppTagInput.vue'
import { loadRecipeTags } from '../recipeSource'
import { SUGGESTIONS_MAX, TAGS_MAX, TAG_MAX_LENGTH, suggestTags, type TagCount } from '../tags'
import type { RecipeEditor } from './recipeEditor'
import { useEditorMoves } from './useEditorMoves'

const props = defineProps<{ editor: RecipeEditor; errors: Record<string, string> }>()

const { announce } = useEditorMoves()
const query = ref('')
const notice = ref('')
const household = ref<TagCount[]>([])

onMounted(async () => {
  household.value = (await loadRecipeTags()) ?? []
})

const suggestions = computed(() => suggestTags(household.value, query.value, props.editor.draft.tags).slice(0, SUGGESTIONS_MAX))

const problem = computed(
  () =>
    props.errors.tags ??
    Object.entries(props.errors)
      .filter(([name]) => name.startsWith('tags['))
      .map(([, message]) => message)[0],
)

function say(message: string) {
  notice.value = message
  if (message) announce(message)
}

async function submit(text: string) {
  say(props.editor.addTag(text))
  await nextTick()
  query.value = ''
}

function remove(label: string) {
  say(props.editor.removeTag(label))
}
</script>

<template>
  <section class="space-y-3" aria-labelledby="editor-tags" data-tags-editor>
    <h2 id="editor-tags" class="text-lg font-semibold">Tags</h2>
    <AppTagInput
      v-model:query="query"
      label="Tags"
      name="tags"
      :tags="editor.draft.tags"
      :suggestions="suggestions"
      :notice="notice"
      :error="problem"
      :hint="`Press Enter or type a comma to add. Up to ${TAGS_MAX} tags, ${TAG_MAX_LENGTH} characters each.`"
      @submit="submit"
      @pick="submit"
      @announce="announce"
      @remove="remove"
    />
  </section>
</template>
