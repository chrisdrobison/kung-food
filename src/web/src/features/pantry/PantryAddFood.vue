<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import type { KnownFoodDetail } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import { failureMessage, findFoods } from './pantrySource'

const props = defineProps<{ locationName: string; held: string[]; locked: boolean }>()
const emit = defineEmits<{ add: [food: KnownFoodDetail] }>()

const text = ref('')
const found = ref<KnownFoodDetail[] | null>(null)
const searching = ref(false)
const problem = ref<string | null>(null)

const choices = computed(() => (found.value ?? []).filter((food) => !props.held.includes(food.id)))

let pending: AbortController | undefined
let timer: ReturnType<typeof setTimeout> | undefined

watch(text, (value) => {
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
})

onBeforeUnmount(() => {
  clearTimeout(timer)
  pending?.abort()
})

function add(food: KnownFoodDetail) {
  emit('add', food)
  text.value = ''
  found.value = null
}
</script>

<template>
  <div class="space-y-2" data-pantry-add-food-form>
    <AppSearchField v-model="text" :label="`Add a food to ${locationName}`" :maxlength="100" clear-label="Clear the food search" @clear="text = ''" />
    <p v-if="searching" class="text-ink-muted">Looking for foods…</p>
    <p v-else-if="found && choices.length === 0" class="text-ink-muted" data-pantry-food-nothing>
      {{ found.length === 0 ? 'No food by that name.' : 'Already here.' }}
    </p>
    <ul v-if="choices.length > 0" class="divide-y divide-line" data-pantry-food-results>
      <li v-for="food in choices" :key="food.id" class="flex items-center justify-between gap-2 py-1" data-pantry-food-result :data-food-id="food.id">
        <span class="min-w-0 break-words">{{ food.name }}</span>
        <AppButton variant="secondary" label="Add" :aria-label="`Add ${food.name} to ${locationName}`" :disabled="locked" data-pantry-add-food @click="add(food)" />
      </li>
    </ul>
    <AppAlert v-if="problem" tone="caution">{{ problem }}</AppAlert>
  </div>
</template>
