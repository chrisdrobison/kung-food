<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { RecipePhotoDetail } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppFileInput from '@/ui/AppFileInput.vue'
import AppPhoto from '@/ui/AppPhoto.vue'
import { photoAccept } from './recipePhoto'
import type { HeldPhoto } from './useHeldPhoto'
import { useRecipePhoto } from './useRecipePhoto'

const props = defineProps<{ recipeId?: string; title: string; photo?: RecipePhotoDetail | null; mode?: 'view' | 'edit'; held?: HeldPhoto }>()
const reading = computed(() => props.mode === 'view')

const { facts } = useRecipePhoto(props.recipeId ?? '', props.photo)

const chosen = ref<File | null>(null)
const previewBroken = ref(false)

watch(chosen, (file) => {
  if (!file) return
  props.held?.choose(file)
  chosen.value = null
})
watch(
  () => props.held?.previewUrl.value,
  () => (previewBroken.value = false),
)

const holding = computed(() => props.held?.file.value ?? null)
const removing = computed(() => props.held?.removal.value === true)
const sizes = computed(() => (reading.value ? '(min-width: 48rem) 48rem, 100vw' : '16rem'))
// Reading shows a photo that exists; adding, replacing and removing are for the editor.
const shown = computed(() => !reading.value || facts.value?.state === 'ready' || facts.value?.state === 'processing')
const pendingState = computed(() => (holding.value ? 'new' : removing.value ? 'removal' : 'none'))
const pendingWords = computed(() =>
  holding.value ? 'New photo, saved when you save the recipe' : removing.value ? 'The photo will be removed when you save the recipe' : '',
)
const previewable = computed(() => !previewBroken.value && !/hei[cf]/i.test(`${holding.value?.type} ${holding.value?.name}`))
</script>

<template>
  <section v-if="shown" aria-label="Photo" class="mb-4 space-y-3" :class="reading ? 'max-w-3xl' : 'sm:max-w-xl'" data-recipe-photo :data-photo-state="facts?.state ?? 'none'" :data-photo-pending="pendingState">
    <template v-if="holding">
      <img
        v-if="previewable && held?.previewUrl.value"
        :src="held.previewUrl.value"
        :alt="`New photo of ${title}, not saved yet`"
        class="max-h-64 max-w-64 rounded-lg"
        data-photo-preview
        @error="previewBroken = true"
      />
      <p
        v-else
        class="flex min-h-24 max-w-64 items-center justify-center break-all rounded-lg bg-sunken p-3 text-center text-ink-muted"
        data-photo-preview-name
      >
        {{ holding.name }}
      </p>
    </template>
    <AppPhoto
      v-else-if="facts && facts.state !== 'failed'"
      class="rounded-lg"
      :class="[reading ? '' : 'max-w-64', removing ? 'opacity-50' : '']"
      :banner="reading"
      :alt="`Photo of ${title}`"
      :width="facts.width"
      :height="facts.height"
      :placeholder="facts.placeholder"
      :avif="facts.sources?.avif"
      :webp="facts.sources?.webp"
      :src="facts.sources?.src"
      :sizes="sizes"
    />
    <p v-if="facts?.state === 'processing' && !holding" role="status" class="text-ink-muted" data-photo-preparing>Preparing the photo…</p>
    <AppAlert v-if="facts?.state === 'failed' && !holding" title="The photo could not be prepared" data-photo-failed>
      {{ facts.failureReason }}
    </AppAlert>
    <AppAlert v-if="held?.problem.value" data-photo-problem>{{ held.problem.value }}</AppAlert>

    <template v-if="!reading && held">
      <p :role="pendingWords ? 'status' : undefined" class="text-sm text-ink-muted" data-photo-pending-words>{{ pendingWords }}</p>
      <div class="flex flex-wrap items-end gap-3">
        <div class="min-w-0 flex-1 basis-60">
          <AppFileInput
            v-model="chosen"
            :label="holding ? 'Choose a different photo' : facts?.state === 'failed' ? 'Try another photo' : facts ? 'Replace the photo' : 'Add a photo'"
            :accept="photoAccept"
            name="photo"
          />
        </div>
        <AppButton v-if="holding" variant="quiet" label="Discard new photo" @click="held.discard()" />
        <AppButton v-else-if="removing" variant="quiet" label="Keep the photo" @click="held.keep()" />
        <AppButton v-else-if="facts" variant="quiet" label="Remove photo" @click="held.markRemoval()" />
      </div>
    </template>
  </section>
</template>
