<script setup lang="ts">
import { computed } from 'vue'
import type { CookLogSummaryDetail } from '@/api'
import { formatCookDate } from '@/features/cookLog/cookLog'
import { getTodayDate } from '@/features/planning/weekDates'

const props = defineProps<{ cookLog?: CookLogSummaryDetail | null }>()

const note = computed(() => props.cookLog?.lastNote)
const heading = computed(() => (note.value?.cookedOn === props.cookLog?.lastCookedOn ? 'Note from last time' : `Note from ${formatCookDate(note.value!.cookedOn, getTodayDate())}`))
</script>

<template>
  <div v-if="note" class="mb-2 max-w-[34em] text-base leading-snug lg:mb-6 lg:text-[1.0625rem] lg:leading-normal" data-last-note>
    <p class="text-sm font-semibold text-primary">{{ heading }}</p>
    <p class="break-words whitespace-pre-line">{{ note.text }}</p>
  </div>
</template>
