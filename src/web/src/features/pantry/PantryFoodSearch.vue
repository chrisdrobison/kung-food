<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import type { KnownFoodDetail } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import { failureMessage, findFoods } from './pantrySource'

const props = withDefaults(
  defineProps<{
    label: string
    /** What choosing a food does, on its button. */
    action: string
    actionFor: (name: string) => string
    held: string[]
    locked?: boolean
    start?: string
    /** What it says when every food found is held already. */
    heldNote?: string
    hideLabel?: boolean
  }>(),
  { start: '', heldNote: 'Already here.' },
)
const emit = defineEmits<{ choose: [food: KnownFoodDetail]; typing: [] }>()

const text = ref(props.start)
const found = ref<KnownFoodDetail[] | null>(null)
const searching = ref(false)
const problem = ref<string | null>(null)

const choices = computed(() => (found.value ?? []).filter((food) => !props.held.includes(food.id)))

let pending: AbortController | undefined
let timer: ReturnType<typeof setTimeout> | undefined

watch(text, search, { immediate: true })
watch(text, (value) => {
  if (value) emit('typing')
})

function search(value: string) {
  clearTimeout(timer)
  pending?.abort()
  if (!value.trim()) {
    found.value = null
    searching.value = false
    return
  }
  searching.value = true
  timer = setTimeout(async () => {
    pending = new AbortController()
    const mine = pending
    try {
      const answer = await findFoods(value.trim(), mine.signal)
      if (mine.signal.aborted) return
      found.value = answer
      problem.value = null
    } catch (error) {
      if (mine.signal.aborted) return
      found.value = null
      problem.value = failureMessage(error)
    } finally {
      if (!mine.signal.aborted) searching.value = false
    }
  }, 250)
}

onBeforeUnmount(() => {
  clearTimeout(timer)
  pending?.abort()
})

function choose(food: KnownFoodDetail) {
  emit('choose', food)
  text.value = ''
  found.value = null
}

const field = ref<HTMLElement | null>(null)
defineExpose({ focus: () => field.value?.querySelector('input')?.focus() })
</script>

<template>
  <div ref="field" class="space-y-2" data-pantry-add-food-form>
    <AppSearchField v-model="text" :label="label" :hide-label="hideLabel" :placeholder="hideLabel ? label : undefined" :maxlength="100" clear-label="Clear the food search" @clear="text = ''" />
    <slot v-if="text.trim()" name="before-results" />
    <p v-if="searching" class="text-ink-muted">Looking for foods…</p>
    <p v-else-if="found && choices.length === 0" class="text-ink-muted" data-pantry-food-nothing>
      {{ found.length === 0 ? 'No food by that name.' : heldNote }}
    </p>
    <ul v-if="choices.length > 0" class="divide-y divide-line" data-pantry-food-results>
      <li v-for="food in choices" :key="food.id" class="flex items-center justify-between gap-2 py-1" data-pantry-food-result :data-food-id="food.id">
        <span class="min-w-0 break-words">{{ food.name }}</span>
        <AppButton variant="secondary" :label="action" :aria-label="actionFor(food.name)" :disabled="locked" data-pantry-add-food @click="choose(food)" />
      </li>
    </ul>
    <AppAlert v-if="problem" tone="caution">{{ problem }}</AppAlert>
  </div>
</template>
