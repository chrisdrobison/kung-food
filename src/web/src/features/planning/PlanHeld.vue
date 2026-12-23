<script setup lang="ts">
import { computed } from 'vue'
import type { RecipeFoodConflictDetail, RecipeListItem } from '@/api'
import VerdictMark from '@/features/recipe/VerdictMark.vue'
import { describeVerdict } from '@/features/recipe/verdicts'
import AppButton from '@/ui/AppButton.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import MealWarnings from './MealWarnings.vue'

// `bar` is the phone's form, above the shelf; the other is the line under the heading.
const props = defineProps<{ recipe: RecipeListItem; conflicts: readonly RecipeFoodConflictDetail[]; bar?: boolean; chooseTone: (eaterId: string) => number }>()
const emit = defineEmits<{ putBack: [] }>()

const ranks = { Refused: 0, Tolerated: 1, Liked: 2, Loved: 3 }
const lowest = computed(() => [...(props.recipe.verdicts ?? [])].sort((a, b) => ranks[a.verdict] - ranks[b.verdict])[0])
</script>

<template>
  <div v-if="bar" class="flex items-center gap-3 bg-primary px-4 py-1.5 text-(--kf-on-primary)" data-plan-hold-bar>
    <div class="min-w-0 flex-1 space-y-1">
      <p class="text-[0.9375rem] leading-5 font-semibold break-words">Where should {{ recipe.title }} go?</p>
      <p v-if="lowest" class="text-sm">{{ describeVerdict(lowest.eaterName, lowest.verdict) }}</p>
      <MealWarnings :conflicts="conflicts" boxed />
    </div>
    <AppIconButton icon="lucide:x" label="Put it back" class="text-(--kf-on-primary)" @click="emit('putBack')" />
  </div>
  <div v-else class="flex flex-wrap items-center gap-x-4 gap-y-2" data-plan-held>
    <p class="break-words">Drop <strong>{{ recipe.title }}</strong> on a day, or click one.</p>
    <span v-for="verdict in recipe.verdicts ?? []" :key="verdict.eaterId" class="flex items-center gap-1.5 text-sm">
      <VerdictMark :name="verdict.eaterName" :verdict="verdict.verdict" :tone="chooseTone(verdict.eaterId)" />
      <span aria-hidden="true">{{ verdict.verdict }}</span>
    </span>
    <MealWarnings :conflicts="conflicts" boxed />
    <AppButton small variant="secondary" label="Put it back" data-plan-put-back @click="emit('putBack')" />
  </div>
</template>
