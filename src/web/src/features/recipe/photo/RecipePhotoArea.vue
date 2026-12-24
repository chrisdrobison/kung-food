<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { RecipePhotoDetail } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppFileInput from '@/ui/AppFileInput.vue'
import AppPhoto from '@/ui/AppPhoto.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import CropPhotoButton from '@/features/photo-edit/CropPhotoButton.vue'
import TakePhotoButton from '@/features/photo-edit/TakePhotoButton.vue'
import RecipeCover from '../cover/RecipeCover.vue'
import { photoAccept } from './recipePhoto'
import type { HeldPhoto } from './useHeldPhoto'
import { useRecipePhoto } from './useRecipePhoto'

const props = defineProps<{ recipeId?: string; title: string; photo?: RecipePhotoDetail | null; held: HeldPhoto }>()
useErrorToast(() => props.held.problem.value)

const { facts } = useRecipePhoto(props.recipeId ?? '', props.photo)

const chosen = ref<File | null>(null)
const previewBroken = ref(false)
const taken = ref<File | null>(null)

watch([chosen, taken], ([file, photo]) => {
  if (!file && !photo) return
  props.held.choose((file ?? photo)!)
  chosen.value = null
  taken.value = null
})
watch(
  () => props.held.previewUrl.value,
  () => (previewBroken.value = false),
)

const holding = computed(() => props.held.file.value)
const removing = computed(() => props.held.removal.value)
const pendingState = computed(() => (holding.value ? 'new' : removing.value ? 'removal' : 'none'))
const pendingWords = computed(() =>
  holding.value ? 'New photo, saved when you save the recipe' : removing.value ? 'The photo will be removed when you save the recipe' : '',
)
const previewable = computed(() => !previewBroken.value && !/hei[cf]/i.test(`${holding.value?.type} ${holding.value?.name}`))
const stored = computed(() => (facts.value && facts.value.state !== 'failed' ? facts.value : null))
/** A new recipe with no photo yet: there is no picture for the buttons to lie on. */
const bare = computed(() => !props.recipeId && !holding.value)
const preparing = computed(() => facts.value?.state === 'processing' && !holding.value)
</script>

<template>
  <section aria-label="Photo" class="flex flex-col" data-recipe-photo :data-photo-state="facts?.state ?? 'none'" :data-photo-pending="pendingState">
    <div class="relative h-47.5 sm:h-72 lg:h-auto lg:min-h-95 lg:flex-1">
      <div class="absolute inset-0 overflow-hidden" data-photo-picture>
        <template v-if="holding">
          <img
            v-if="previewable && held.previewUrl.value"
            :src="held.previewUrl.value"
            :alt="`New photo of ${title}, not saved yet`"
            class="size-full object-cover"
            data-photo-preview
            @error="previewBroken = true"
          />
          <p v-else class="flex size-full items-center justify-center bg-sunken p-3 text-center break-all text-ink-muted" data-photo-preview-name>{{ holding.name }}</p>
        </template>
        <AppPhoto
          v-else-if="stored"
          fill
          :class="removing ? 'opacity-50' : ''"
          :alt="`Photo of ${title}`"
          :width="stored.width"
          :height="stored.height"
          :placeholder="stored.placeholder"
          :avif="stored.sources?.avif"
          :webp="stored.sources?.webp"
          :src="stored.sources?.src"
          sizes="(min-width: 64rem) 50vw, 100vw"
        />
        <RecipeCover v-else-if="recipeId" :title="title" data-photo-empty />
        <span v-else class="block size-full bg-line/60" data-photo-empty />
      </div>

      <div class="absolute flex flex-wrap items-center gap-2 pointer-coarse:gap-3" :class="bare ? 'inset-0 justify-center' : 'bottom-3.5 left-3.5 right-3.5'" data-photo-actions>
        <AppFileInput
          v-model="chosen"
          compact
          :on-picture="!bare"
          :in-row="bare"
          icon="lucide:camera"
          :label="holding ? 'Choose a different photo' : facts?.state === 'failed' ? 'Try another photo' : facts ? 'Change photo' : 'Add a photo'"
          :accept="photoAccept"
          name="photo"
        />
        <TakePhotoButton v-model="taken" :on-picture="!bare" />
        <CropPhotoButton v-if="holding && previewable && held.previewUrl.value" :file="holding" on-picture @use="held.choose($event)" />
        <AppButton v-if="holding" class="whitespace-nowrap" variant="picture" label="Discard new photo" @click="held.discard()" />
        <AppButton v-else-if="removing" class="whitespace-nowrap" variant="picture" label="Keep the photo" @click="held.keep()" />
        <AppIconButton v-else-if="facts" full variant="picture" icon="lucide:trash-2" label="Remove photo" @click="held.markRemoval()" />
      </div>
    </div>

    <p v-if="preparing" role="status" class="px-4 py-1 text-sm text-ink-muted" data-photo-preparing>Preparing the photo…</p>
    <AppAlert v-if="facts?.state === 'failed' && !holding" class="m-3" title="The photo could not be prepared" data-photo-failed>
      {{ facts.failureReason }}
    </AppAlert>
    <p :role="pendingWords ? 'status' : undefined" class="sr-only" data-photo-pending-words>{{ pendingWords }}</p>
  </section>
</template>
