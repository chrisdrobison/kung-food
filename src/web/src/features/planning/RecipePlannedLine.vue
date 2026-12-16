<script setup lang="ts">
import { onMounted, ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import { loadNextPlanned } from './planningSource'
import { localDate, mondayOf, plannedWords } from './weekDates'

const props = defineProps<{ recipeId: string; offline?: boolean; refresh?: number }>()

const next = ref<string | null>(null)
const today = ref(localDate())

async function read() {
  if (props.offline) return
  today.value = localDate()
  try {
    next.value = await loadNextPlanned(props.recipeId, today.value)
  } catch {
    next.value = null
  }
}

onMounted(read)
watch(() => props.refresh, read)
</script>

<template>
  <p v-if="next" class="mt-2" data-recipe-planned :data-date="next">
    <RouterLink :to="`/plan/${mondayOf(next)}`" class="inline-flex min-h-(--kf-target) items-center underline"
      >Planned for {{ plannedWords(next, today) }}</RouterLink
    >
  </p>
</template>
