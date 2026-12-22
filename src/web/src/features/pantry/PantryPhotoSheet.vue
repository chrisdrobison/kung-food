<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { KnownFoodDetail, PantryLocationDetail, PantryPlacement } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import AppFilesInput from '@/ui/AppFilesInput.vue'
import AppSelect from '@/ui/AppSelect.vue'
import AppSheet from '@/ui/AppSheet.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import PantryFoodChoices from './PantryFoodChoices.vue'
import { getFoodKey, type PantryFood } from './pantryFoods'
import { getFailureMessage, getPhotosRefusal, proposeFromPhotos, proposeFromReceipt } from './pantrySource'
import { usePantry } from './usePantry'

const props = withDefaults(defineProps<{ locations: PantryLocationDetail[]; mode?: 'shelf' | 'receipt' }>(), { mode: 'shelf' })
const open = defineModel<boolean>('open', { default: false })

const { problem, stockFoods } = usePantry()

const files = ref<File[]>([])
const location = ref('')
const stage = ref<'choose' | 'reading' | 'proposed'>('choose')
const refusal = ref<string | null>(null)
useErrorToast(refusal)
const foods = ref<PantryFood[]>([])
const entries = ref<PantryPlacement[]>([])
const working = ref(false)

const options = computed(() => props.locations.map((place) => ({ label: place.name, value: place.id })))

watch(
  open,
  (now) => {
    if (!now) return
    files.value = []
    stage.value = 'choose'
    refusal.value = null
    entries.value = []
    problem.value = null
    if (!props.locations.some((place) => place.id === location.value)) location.value = props.locations[0]?.id ?? ''
  },
  { immediate: true },
)

async function read() {
  const why = getPhotosRefusal(files.value)
  if (why) {
    refusal.value = why
    return
  }
  refusal.value = null
  stage.value = 'reading'
  try {
    const proposal = await (props.mode === 'receipt' ? proposeFromReceipt : proposeFromPhotos)(files.value)
    foods.value = [...proposal.foods.map((food) => ({ id: food.foodId, name: food.name })), ...proposal.notMatched.map((name) => ({ name, unticked: true }))]
    stage.value = 'proposed'
  } catch (error) {
    refusal.value = getFailureMessage(error)
    stage.value = 'choose'
  }
}

function change(key: string, to: KnownFoodDetail) {
  foods.value = foods.value.map((food) => (getFoodKey(food) === key ? { id: to.id, name: to.name } : food))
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
  <AppSheet v-model:open="open" :title="mode === 'receipt' ? 'From a receipt' : 'Add from a photo'">
    <form v-if="stage === 'choose'" class="space-y-3" novalidate data-pantry-photo-choose @submit.prevent="read">
      <AppFilesInput v-model="files" label="Photos" accept="image/*" :hint="mode === 'receipt' ? 'A long receipt can go in up to three photos. They are not kept.' : 'One to three photos. They are not kept.'" name="pantry-photos" />
      <AppSelect v-model="location" label="Location for the photos" :options="options" />
      <div class="flex justify-end gap-2">
        <AppButton variant="secondary" label="Cancel" @click="open = false" />
        <AppButton type="submit" label="Read photos" data-pantry-photo-read />
      </div>
    </form>

    <p v-else-if="stage === 'reading'" class="text-ink-muted" role="status" data-pantry-photo-reading>{{ mode === 'receipt' ? 'Reading the receipt…' : 'Reading the photos…' }}</p>

    <form v-else class="space-y-3" novalidate data-pantry-photo-proposed @submit.prevent="confirm">
      <p v-if="foods.length === 0" class="text-ink-muted" data-pantry-photo-nothing>No foods found in the photos.</p>
      <PantryFoodChoices v-else v-model:entries="entries" :foods="foods" :locations="locations" :fallback="location" changeable @change="change" />
      <div class="flex justify-end gap-2">
        <AppButton variant="secondary" label="Cancel" @click="open = false" />
        <AppButton type="submit" label="Put in pantry" :loading="working" :disabled="entries.length === 0" data-pantry-photo-confirm />
      </div>
    </form>
  </AppSheet>
</template>
