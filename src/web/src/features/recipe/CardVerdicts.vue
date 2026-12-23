<script setup lang="ts">
import type { RecipeListVerdictDetail } from '@/api'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppIcon from '@/ui/AppIcon.vue'
import type { AppIconName } from '@/ui/icons'
import { chooseTone, describeVerdict, type Person } from './verdicts'

defineProps<{ verdicts: readonly RecipeListVerdictDetail[]; people: readonly Person[] }>()

const marks: Record<RecipeListVerdictDetail['verdict'], { icon: AppIconName; ink: string }> = {
  Loved: { icon: 'lucide:heart', ink: 'text-primary [&_*]:fill-current' },
  Liked: { icon: 'lucide:thumbs-up', ink: 'text-primary' },
  Tolerated: { icon: 'lucide:meh', ink: 'text-tone-caution-ink' },
  Refused: { icon: 'lucide:thumbs-down', ink: 'text-tone-bad-ink' },
}
</script>

<template>
  <ul class="mt-1.5 flex flex-wrap gap-x-3 gap-y-1" data-verdicts>
    <li v-for="verdict in verdicts" :key="verdict.eaterId" class="flex items-center gap-1.5" :data-verdict="verdict.verdict">
      <AppAvatar small :name="verdict.eaterName" :tone="chooseTone(people, verdict.eaterId)" />
      <AppIcon :name="marks[verdict.verdict].icon" class="size-[1.0625rem] shrink-0" :class="marks[verdict.verdict].ink" />
      <span class="sr-only">{{ describeVerdict(verdict.eaterName, verdict.verdict) }}</span>
    </li>
  </ul>
</template>
