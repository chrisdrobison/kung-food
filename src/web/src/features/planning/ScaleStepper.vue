<script setup lang="ts">
import { computed } from 'vue'
import type { Fraction } from '@/api'
import { formatScaleText } from '@/features/cookLog/cookLog'
import { parseScale } from '@/features/recipe/recipeModel'
import { formatFactor } from '@/features/recipe/servings'
import AppIconButton from '@/ui/AppIconButton.vue'
import { stepScale } from './scaleSteps'

const props = defineProps<{ scale: Fraction; disabled?: boolean }>()
const emit = defineEmits<{ step: [direction: 1 | -1] }>()

const less = computed(() => stepScale(props.scale, -1))
const more = computed(() => stepScale(props.scale, 1))
const words = computed(() => formatFactor(parseScale(formatScaleText(props.scale))))
</script>

<template>
  <div class="flex items-center gap-3">
    <AppIconButton icon="lucide:minus" label="Cook less" variant="secondary" :disabled="disabled || !less" @click="emit('step', -1)" />
    <span class="min-w-12 text-center font-heading text-xl font-bold" aria-live="polite" data-scale-value>{{ words }}</span>
    <AppIconButton icon="lucide:plus" label="Cook more" variant="secondary" :disabled="disabled || !more" @click="emit('step', 1)" />
  </div>
</template>
