<script setup lang="ts">
import { computed } from 'vue'
import type { RecipeListItem } from '@/api'
import { listShortWarnings } from '@/features/planning/shortWarnings'
import { formatMinutes } from '@/features/recipe/servings'
import AppIcon from '@/ui/AppIcon.vue'

/** What a shared recipe's card says under its name: its time, what someone here does not eat, whether it is new, and its comments. */
const props = defineProps<{ recipe: RecipeListItem }>()

const time = computed(() => (props.recipe.totalMinutes == null ? '' : formatMinutes(Number(props.recipe.totalMinutes))))
const warnings = computed(() => listShortWarnings(props.recipe.shared?.foodConflicts ?? []))
const comments = computed(() => Number(props.recipe.shared?.commentCount ?? 0))
const parts = computed(() => [
  ...(time.value ? [{ key: 'time', text: time.value, tone: '', allergy: false }] : []),
  ...warnings.value.map((warning) => ({
    key: warning.key,
    text: warning.text,
    tone: warning.allergy ? 'font-bold text-tone-bad-ink' : 'font-semibold text-tone-caution-ink',
    allergy: warning.allergy,
  })),
  ...(props.recipe.shared?.isNew ? [{ key: 'new', text: 'New', tone: 'font-bold text-cook-text', allergy: false }] : []),
])
</script>

<template>
  <span v-if="parts.length > 0" class="mt-0.5 block text-sm text-ink-muted [overflow-wrap:anywhere]" data-recipe-line>
    <template v-for="(part, at) in parts" :key="part.key"
      >{{ at > 0 ? ' · ' : '' }}<span :class="part.tone"><span v-if="part.allergy" class="sr-only">Allergy. </span>{{ part.text }}</span></template
    >
  </span>
  <span v-if="comments > 0" class="mt-1 flex items-center gap-1.5 text-sm font-semibold text-ink-muted" data-recipe-comment-count>
    <AppIcon name="lucide:message-square" class="size-4 shrink-0" aria-hidden="true" />
    <span aria-hidden="true">{{ comments }}</span>
    <span class="sr-only">{{ comments }} {{ comments === 1 ? 'comment' : 'comments' }}</span>
  </span>
</template>
