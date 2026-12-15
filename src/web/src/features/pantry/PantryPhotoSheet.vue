<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { PantryLocationDetail, PantryPhotoProposalDetail, PantryPlacement } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppFilesInput from '@/ui/AppFilesInput.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppSheet from '@/ui/AppSheet.vue'
import PantryFoodChoices from './PantryFoodChoices.vue'
import { failureMessage, photosRefusal, proposeFromPhotos } from './pantrySource'
import { usePantry } from './usePantry'

const props = defineProps<{ locations: PantryLocationDetail[] }>()
const open = defineModel<boolean>('open', { default: false })

const { problem, stockFoods } = usePantry()

const files = ref<File[]>([])
const location = ref('')
const stage = ref<'choose' | 'reading' | 'proposed'>('choose')
const refusal = ref<string | null>(null)
const proposal = ref<PantryPhotoProposalDetail | null>(null)
const entries = ref<PantryPlacement[]>([])
const working = ref(false)

const options = computed(() => props.locations.map((place) => ({ label: place.name, value: place.id })))
const foods = computed(() => (proposal.value?.foods ?? []).map((food) => ({ id: food.foodId, name: food.name })))
const nothing = computed(() => proposal.value !== null && proposal.value.foods.length === 0 && proposal.value.notMatched.length === 0)

watch(
  open,
  (now) => {
    if (!now) return
    files.value = []
    stage.value = 'choose'
    refusal.value = null
    proposal.value = null
    problem.value = null
    if (!props.locations.some((place) => place.id === location.value)) location.value = props.locations[0]?.id ?? ''
  },
  { immediate: true },
)

async function read() {
  const why = photosRefusal(files.value)
  if (why) {
    refusal.value = why
    return
  }
  refusal.value = null
  stage.value = 'reading'
  try {
    proposal.value = await proposeFromPhotos(files.value)
    stage.value = 'proposed'
  } catch (error) {
    refusal.value = failureMessage(error)
    stage.value = 'choose'
  }
}

async function confirm() {
  if (working.value) return
  working.value = true
  try {
    if (await stockFoods(entries.value)) open.value = false
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppSheet v-model:open="open" title="Add from a photo">
    <form v-if="stage === 'choose'" class="space-y-3" novalidate data-pantry-photo-choose @submit.prevent="read">
      <AppFilesInput v-model="files" label="Photos" accept="image/*" hint="One to three photos. They are not kept." name="pantry-photos" />
      <AppSelect v-model="location" label="Location for the photos" :options="options" />
      <AppAlert v-if="refusal" data-pantry-photo-refusal>{{ refusal }}</AppAlert>
      <div class="flex justify-end gap-2">
        <AppButton variant="secondary" label="Cancel" @click="open = false" />
        <AppButton type="submit" label="Read photos" data-pantry-photo-read />
      </div>
    </form>

    <p v-else-if="stage === 'reading'" class="text-ink-muted" role="status" data-pantry-photo-reading>Reading the photos…</p>

    <form v-else class="space-y-3" novalidate data-pantry-photo-proposed @submit.prevent="confirm">
      <p v-if="nothing" class="text-ink-muted" data-pantry-photo-nothing>No foods found in the photos.</p>
      <template v-if="foods.length > 0">
        <p class="text-ink-muted">Checked foods go in as have.</p>
        <PantryFoodChoices v-model:entries="entries" :foods="foods" :locations="locations" :fallback="location" />
      </template>
      <div v-if="proposal && proposal.notMatched.length > 0" data-pantry-photo-not-matched>
        <p class="text-ink-muted">Not added, add by hand:</p>
        <ul class="list-disc pl-6">
          <li v-for="name in proposal.notMatched" :key="name">{{ name }}</li>
        </ul>
      </div>
      <AppAlert v-if="problem" data-pantry-photo-problem>{{ problem }}</AppAlert>
      <div class="flex justify-end gap-2">
        <AppButton variant="secondary" label="Cancel" @click="open = false" />
        <AppButton type="submit" label="Put in pantry" :loading="working" :disabled="entries.length === 0" data-pantry-photo-confirm />
      </div>
    </form>
  </AppSheet>
</template>
