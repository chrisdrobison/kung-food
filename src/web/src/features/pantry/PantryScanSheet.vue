<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import type { KnownFoodDetail, PantryLocationDetail, PantryPlacement } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppFileInput from '@/ui/AppFileInput.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppSheet from '@/ui/AppSheet.vue'
import { useAppToast } from '@/ui/useAppToast'
import { openDetector, readPhoto, startCamera, type Detector, type RunningCamera } from './barcodeReader'
import PantryFoodChoices from './PantryFoodChoices.vue'
import PantryFoodSearch from './PantryFoodSearch.vue'
import { lookupFailure, resultOf, scanHint, scanInfo, scanToast, type ScanFood, type ScanResult } from './pantryScan'
import { lookUpBarcode } from './pantrySource'
import { usePantry } from './usePantry'

const props = defineProps<{ locations: PantryLocationDetail[] }>()
const open = defineModel<boolean>('open', { default: false })

const { problem, stockFoods } = usePantry()
const toast = useAppToast()

type Step = 'scanning' | 'looking' | 'result'

const step = ref<Step>('scanning')
const camera = ref<'starting' | 'live' | 'unavailable'>('starting')
const typing = ref(false)
const typed = ref('')
const photo = ref<File | null>(null)
const refusal = ref<string | null>(null)
const result = ref<ScanResult | null>(null)
const failure = ref<{ message: string; canChoose: boolean } | null>(null)
const barcode = ref<string | null>(null)
const chosen = ref<ScanFood | null>(null)
const choosing = ref(false)
const lastLocation = ref('')
const entries = ref<PantryPlacement[]>([])
const working = ref(false)
const video = ref<HTMLVideoElement | null>(null)

let running: RunningCamera | undefined
let detector: Promise<Detector> | undefined
let session = 0

const shown = computed<ScanFood | null>(() => chosen.value ?? (result.value?.kind === 'food' ? result.value.food : null))
const foods = computed(() => (shown.value ? [shown.value] : []))
const notes = computed(() => {
  const note = result.value?.kind === 'food' && !chosen.value ? result.value.productName : null
  return shown.value && note ? { [shown.value.id]: note } : {}
})
const message = computed(() => failure.value?.message ?? (result.value && result.value.kind !== 'food' ? result.value.message : null))
const searchStart = computed(() => (result.value?.kind === 'unmatched' ? result.value.productName : ''))
const canChoose = computed(() => (failure.value ? failure.value.canChoose : result.value !== null && result.value.kind !== 'food'))

function stopCamera() {
  running?.stop()
  running = undefined
}

async function startScanning() {
  session += 1
  const mine = session
  stopCamera()
  step.value = 'scanning'
  result.value = null
  failure.value = null
  chosen.value = null
  choosing.value = false
  refusal.value = null
  typed.value = ''
  photo.value = null
  barcode.value = null
  problem.value = null
  camera.value = 'starting'
  await nextTick()
  try {
    detector ??= openDetector()
    const live = await startCamera(await detector, video.value as HTMLVideoElement, (digits) => void look(digits))
    if (mine !== session || !open.value) {
      live.stop()
      return
    }
    running = live
    camera.value = 'live'
  } catch {
    if (mine !== session) return
    camera.value = 'unavailable'
    detector = undefined
  }
}

async function look(digits: string) {
  const mine = ++session
  stopCamera()
  step.value = 'looking'
  failure.value = null
  try {
    const found = await lookUpBarcode(digits)
    if (mine !== session) return
    barcode.value = found.barcode
    result.value = resultOf(found)
  } catch (error) {
    if (mine !== session) return
    result.value = null
    failure.value = lookupFailure(error)
    barcode.value = failure.value.canChoose ? digits : null
  }
  step.value = 'result'
}

function lookUpTyped() {
  const digits = typed.value.trim()
  if (!digits) {
    refusal.value = 'Type the number under the barcode.'
    return
  }
  refusal.value = null
  void look(digits)
}

async function readPicture(file: File | null) {
  if (!file) return
  refusal.value = null
  try {
    detector ??= openDetector()
    const digits = await readPhoto(await detector, file)
    if (digits) void look(digits)
    else refusal.value = 'No barcode found in that photo. Try again, or type the number.'
  } catch {
    detector = undefined
    refusal.value = 'That photo could not be read. Try again, or type the number.'
  } finally {
    photo.value = null
  }
}

function change(_foodId: string, to: KnownFoodDetail) {
  chosen.value = { id: to.id, name: to.name }
}

function pick(food: KnownFoodDetail) {
  chosen.value = { id: food.id, name: food.name }
  choosing.value = false
}

const placeName = (id: string) => props.locations.find((place) => place.id === id)?.name ?? ''

async function putInPantry() {
  const entry = entries.value[0]
  if (working.value || !entry || !shown.value) return
  working.value = true
  try {
    const food = shown.value
    if (await stockFoods([{ ...entry, barcode: barcode.value }])) {
      lastLocation.value = entry.locationId
      toast.say(scanToast(food.name, placeName(entry.locationId)))
      await startScanning()
    }
  } finally {
    working.value = false
  }
}

watch(
  open,
  (now) => {
    if (now) {
      if (!props.locations.some((place) => place.id === lastLocation.value)) lastLocation.value = props.locations[0]?.id ?? ''
      void startScanning()
    } else {
      session += 1
      stopCamera()
    }
  },
  { immediate: true },
)
onBeforeUnmount(() => {
  session += 1
  stopCamera()
})
</script>

<template>
  <AppSheet v-model:open="open" title="Scan a barcode">
    <div class="space-y-3" data-pantry-scan>
      <template v-if="step === 'scanning'">
        <div v-show="camera !== 'unavailable'" class="space-y-2">
          <video ref="video" playsinline muted class="aspect-4/3 w-full rounded-md bg-sunken object-cover" data-pantry-scan-video></video>
          <div class="flex items-center gap-1">
            <p class="text-ink-muted" data-pantry-scan-hint>{{ scanHint }}</p>
            <AppInfo label="About scanning"
              ><p>{{ scanInfo }}</p></AppInfo
            >
          </div>
          <AppButton v-if="!typing" variant="quiet" label="Type the number" data-pantry-scan-type @click="typing = true" />
        </div>

        <div v-if="camera === 'unavailable'" class="space-y-2" data-pantry-scan-fallback>
          <div class="flex items-center gap-1">
            <p class="text-ink-muted">Scan from a photo, or type the number.</p>
            <AppInfo label="About scanning"
              ><p>{{ scanInfo }}</p></AppInfo
            >
          </div>
          <AppFileInput v-model="photo" label="Take a photo" accept="image/*" capture="environment" compact name="pantry-scan-photo" @update:model-value="readPicture" />
        </div>

        <form v-if="camera === 'unavailable' || typing" class="flex items-end gap-2" novalidate data-pantry-scan-typing @submit.prevent="lookUpTyped">
          <div class="min-w-0 flex-1">
            <AppField v-model="typed" label="Type the number" name="pantry-barcode" inputmode="numeric" autocomplete="off" />
          </div>
          <AppButton type="submit" label="Look up" data-pantry-scan-look-up />
        </form>
        <AppAlert v-if="refusal" data-pantry-scan-refusal>{{ refusal }}</AppAlert>
      </template>

      <p v-else-if="step === 'looking'" class="text-ink-muted" role="status" data-pantry-scan-looking>Looking it up…</p>

      <template v-else>
        <PantryFoodChoices
          v-if="shown"
          v-model:entries="entries"
          :foods="foods"
          :locations="locations"
          :fallback="lastLocation"
          :notes="notes"
          plain
          changeable
          @choose="lastLocation = $event"
          @change="change"
        />
        <template v-else>
          <p v-if="message" data-pantry-scan-message>{{ message }}</p>
          <template v-if="canChoose">
            <AppButton variant="secondary" :label="choosing ? 'Cancel' : 'Choose a food'" data-pantry-scan-choose @click="choosing = !choosing" />
            <PantryFoodSearch
              v-if="choosing"
              label="Food for this barcode"
              action="Use"
              :action-for="(name) => `Use ${name} for this barcode`"
              :held="[]"
              :start="searchStart"
              @choose="pick"
            />
          </template>
        </template>
        <AppAlert v-if="problem" data-pantry-scan-problem>{{ problem }}</AppAlert>
        <div class="flex justify-end gap-2">
          <AppButton variant="secondary" label="Scan again" data-pantry-scan-again @click="startScanning" />
          <AppButton v-if="shown" label="Put in pantry" :loading="working" :disabled="entries.length === 0" data-pantry-scan-confirm @click="putInPantry" />
        </div>
      </template>
    </div>
  </AppSheet>
</template>
