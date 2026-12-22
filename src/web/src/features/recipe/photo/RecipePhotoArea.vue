<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { RecipePhotoDetail } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppFileInput from '@/ui/AppFileInput.vue'
import AppPhoto from '@/ui/AppPhoto.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import CropPhotoButton from '@/features/photo-edit/CropPhotoButton.vue'
import TakePhotoButton from '@/features/photo-edit/TakePhotoButton.vue'
import { photoAccept } from './recipePhoto'
import type { HeldPhoto } from './useHeldPhoto'
import { useRecipePhoto } from './useRecipePhoto'

const props = defineProps<{ recipeId?: string; title: string; photo?: RecipePhotoDetail | null; mode?: 'view' | 'edit'; held?: HeldPhoto }>()
const reading = computed(() => props.mode === 'view')
useErrorToast(() => props.held?.problem.value)

const { facts } = useRecipePhoto(props.recipeId ?? '', props.photo)

const chosen = ref<File | null>(null)
const previewBroken = ref(false)

const taken = ref<File | null>(null)

watch([chosen, taken], ([file, photo]) => {
  if (!file && !photo) return
  props.held?.choose((file ?? photo)!)
  chosen.value = null
  taken.value = null
})
watch(
  () => props.held?.previewUrl.value,
  () => (previewBroken.value = false),
)

const holding = computed(() => props.held?.file.value ?? null)
const removing = computed(() => props.held?.removal.value === true)
const sizes = computed(() => (reading.value ? '(min-width: 40rem) 15rem, 5.5rem' : '16rem'))
// Reading shows a photo that exists; adding, replacing and removing are for the editor.
const shown = computed(() => !reading.value || facts.value?.state === 'ready' || facts.value?.state === 'processing')
const pendingState = computed(() => (holding.value ? 'new' : removing.value ? 'removal' : 'none'))
const pendingWords = computed(() =>
  holding.value ? 'New photo, saved when you save the recipe' : removing.value ? 'The photo will be removed when you save the recipe' : '',
)
const previewable = computed(() => !previewBroken.value && !/hei[cf]/i.test(`${holding.value?.type} ${holding.value?.name}`))
</script>

<template>
  <section
    v-if="shown"
    aria-label="Photo"
    :class="reading ? 'w-22 space-y-2 sm:w-60' : 'max-sm:contents sm:space-y-2'"
    data-recipe-photo
    :data-photo-state="facts?.state ?? 'none'"
    :data-photo-pending="pendingState"
  >
    <div class="max-sm:col-start-1 max-sm:row-start-1" data-photo-picture>
      <template v-if="holding">
        <img
          v-if="previewable && held?.previewUrl.value"
          :src="held.previewUrl.value"
          :alt="`New photo of ${title}, not saved yet`"
          class="max-h-64 w-full rounded-lg"
          data-photo-preview
          @error="previewBroken = true"
        />
        <p
          v-else
          class="flex min-h-24 items-center justify-center break-all rounded-lg bg-sunken p-3 text-center text-ink-muted"
          data-photo-preview-name
        >
          {{ holding.name }}
        </p>
      </template>
      <AppPhoto
        v-else-if="facts && facts.state !== 'failed'"
        class="rounded-lg"
        :class="[reading ? 'aspect-square sm:aspect-4/3' : 'w-full', removing ? 'opacity-50' : '']"
        :fill="reading"
        :alt="`Photo of ${title}`"
        :width="facts.width"
        :height="facts.height"
        :placeholder="facts.placeholder"
        :avif="facts.sources?.avif"
        :webp="facts.sources?.webp"
        :src="facts.sources?.src"
        :sizes="sizes"
      />
      <span
        v-else-if="!reading"
        class="flex aspect-4/3 w-full items-center justify-center rounded-lg bg-sunken text-ink-muted"
        data-photo-empty
        aria-hidden="true"
      >
        <AppIcon name="lucide:image" class="size-6" />
      </span>
    </div>
    <div class="space-y-1 empty:hidden max-sm:col-start-2 max-sm:row-start-2" data-photo-actions>
      <p v-if="facts?.state === 'processing' && !holding" role="status" class="text-sm text-ink-muted" data-photo-preparing>Preparing the photo…</p>
      <AppAlert v-if="facts?.state === 'failed' && !holding" title="The photo could not be prepared" data-photo-failed>
        {{ facts.failureReason }}
      </AppAlert>

      <template v-if="!reading && held">
        <p :role="pendingWords ? 'status' : undefined" class="text-sm text-ink-muted" data-photo-pending-words>{{ pendingWords }}</p>
        <div class="-ml-(--kf-px) flex flex-col items-start">
          <AppFileInput
            v-model="chosen"
            compact
            :label="holding ? 'Choose a different photo' : facts?.state === 'failed' ? 'Try another photo' : facts ? 'Change photo' : 'Add a photo'"
            :accept="photoAccept"
            name="photo"
          />
          <TakePhotoButton v-model="taken" />
          <CropPhotoButton v-if="holding && previewable && held?.previewUrl.value" :file="holding" @use="held.choose($event)" />
          <AppButton v-if="holding" class="whitespace-nowrap" variant="quiet" label="Discard new photo" @click="held.discard()" />
          <AppButton v-else-if="removing" class="whitespace-nowrap" variant="quiet" label="Keep the photo" @click="held.keep()" />
          <AppButton v-else-if="facts" class="whitespace-nowrap" variant="quiet" label="Remove photo" @click="held.markRemoval()" />
        </div>
      </template>
    </div>
  </section>
</template>
