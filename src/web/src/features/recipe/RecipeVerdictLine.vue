<script setup lang="ts">
import { computed } from 'vue'
import { formatTimesCooked } from '@/features/cookLog/cookLog'
import { useCookLog } from '@/features/cookLog/useCookLog'
import AppIcon from '@/ui/AppIcon.vue'
import VerdictMark from './VerdictMark.vue'
import { useVerdictTones } from './useVerdictTones'

const props = defineProps<{ recipeId: string }>()
const emit = defineEmits<{ open: [] }>()

const { summary } = useCookLog(props.recipeId)
const readTone = useVerdictTones(props.recipeId, () => (summary.value?.verdicts ?? []).map((verdict) => verdict.eaterId))
const times = computed(() => Number(summary.value?.timesCooked ?? 0))
</script>

<template>
  <button
    v-if="summary"
    type="button"
    aria-haspopup="dialog"
    class="flex min-h-(--kf-hit) cursor-pointer flex-wrap items-center gap-x-3.5 gap-y-1.5 rounded-sm text-left text-[0.9375rem] font-semibold text-primary max-sm:w-full"
    data-verdict-line
    @click="emit('open')"
  >
    <VerdictMark v-for="verdict in summary.verdicts" :key="verdict.eaterId" large :name="verdict.eaterName" :verdict="verdict.verdict" :tone="readTone(verdict.eaterId)" data-latest-verdict />
    <span class="inline-flex items-center gap-1 max-sm:ml-auto">
      <span data-cook-count>{{ formatTimesCooked(times) }}</span>
      <AppIcon name="lucide:chevron-right" class="size-4" aria-hidden="true" />
    </span>
  </button>
</template>
