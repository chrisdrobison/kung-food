<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { RecipePhotoDetail } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppFileInput from '@/ui/AppFileInput.vue'
import AppPhoto from '@/ui/AppPhoto.vue'
import { photoAccept } from './recipePhoto'
import { useRecipePhoto } from './useRecipePhoto'

const props = defineProps<{ recipeId: string; title: string; photo?: RecipePhotoDetail | null; offline?: boolean; mode?: 'view' | 'edit' }>()
const reading = computed(() => props.mode === 'view')

const { working, problem, facts, choose, discard } = useRecipePhoto(props.recipeId, props.photo)

const chosen = ref<File | null>(null)
const confirming = ref(false)

watch(chosen, async (file) => {
  if (!file) return
  await choose(file)
  chosen.value = null
})

async function remove() {
  if (await discard()) confirming.value = false
}

const sizes = computed(() => (reading.value ? '(min-width: 48rem) 48rem, 100vw' : '16rem'))
// Reading shows a photo that exists; adding, replacing and removing are for the editor.
const shown = computed(() => !reading.value || facts.value?.state === 'ready' || facts.value?.state === 'processing')
</script>

<template>
  <section v-if="shown" aria-label="Photo" class="mb-4 space-y-3" :class="reading ? 'max-w-3xl' : 'sm:max-w-xl'" data-recipe-photo :data-photo-state="facts?.state ?? 'none'">
    <AppPhoto
      v-if="facts && facts.state !== 'failed'"
      class="rounded-lg"
      :class="reading ? '' : 'max-w-64'"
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
    <p v-if="facts?.state === 'processing'" role="status" class="text-ink-muted" data-photo-preparing>Preparing the photo…</p>
    <AppAlert v-if="facts?.state === 'failed'" title="The photo could not be prepared" data-photo-failed>
      {{ facts.failureReason }}
    </AppAlert>
    <AppAlert v-if="problem" data-photo-problem>{{ problem }}</AppAlert>

    <p v-if="offline && !reading" class="text-sm text-ink-muted" data-photo-offline>Adding or changing a photo needs a connection.</p>
    <div v-else-if="!reading" class="flex flex-wrap items-end gap-3">
      <div class="min-w-0 flex-1 basis-60">
        <AppFileInput
          v-model="chosen"
          :label="facts?.state === 'failed' ? 'Try another photo' : facts ? 'Replace the photo' : 'Add a photo'"
          :accept="photoAccept"
          :disabled="working"
          name="photo"
        />
      </div>
      <AppButton v-if="facts" variant="quiet" label="Remove photo" :disabled="working" @click="confirming = true" />
    </div>
    <p v-if="working" role="status" class="text-sm text-ink-muted">Sending the photo…</p>

    <AppDialog v-model:open="confirming" title="Remove this photo?">
      <p>The photo is deleted from Kung Food. The recipe stays as it is. This cannot be undone.</p>
      <AppAlert v-if="problem" class="mt-3">{{ problem }}</AppAlert>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" @click="confirming = false" />
        <AppButton variant="danger" label="Remove photo" :loading="working" @click="remove" />
      </template>
    </AppDialog>
  </section>
</template>
