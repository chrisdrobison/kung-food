<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useMediaQuery } from '@/ui/useMediaQuery'
import { buildBookmarkAddress } from './importBookmark'

const open = defineModel<boolean>('open', { default: false })

const fine = useMediaQuery('(any-pointer: fine)')
const address = buildBookmarkAddress(window.location.origin)
const toast = useAppToast()
const code = ref<HTMLElement | null>(null)
const shown = ref(false)
const trigger = ref<HTMLButtonElement | null>(null)

watch(open, () => (shown.value = false))

async function copy() {
  try {
    await navigator.clipboard.writeText(address)
    shown.value = false
    toast.say('Copied.')
  } catch {
    shown.value = true
    await nextTick()
    code.value?.querySelector<HTMLInputElement>('[data-bookmark-code]')?.select()
  }
}
</script>

<template>
  <button
    ref="trigger"
    type="button"
    class="inline-flex min-h-(--kf-hit) cursor-pointer items-center gap-2.5 text-left text-[0.9375rem] font-semibold text-primary hover:underline"
    data-import-bookmark
    @click="open = true"
  >
    <AppIcon name="lucide:bookmark" class="size-(--kf-icon) shrink-0" aria-hidden="true" />
    Site won't let us in? Add a button to your browser
  </button>

  <AppSidePanel v-model:open="open" title="A button for your browser" beside :focus-after-close="() => trigger">
    <div class="space-y-4" data-bookmark-panel>
      <p>For sites that block us or need you to sign in.</p>
      <ol class="space-y-4">
        <li class="flex gap-3">
          <span aria-hidden="true" class="w-3 font-heading text-2xl leading-6 font-extrabold text-(--kf-cook-text)">1</span>
          <div class="min-w-0 space-y-2">
            <p data-step>{{ fine ? 'Drag this to your bookmarks bar.' : "Copy this code and save it as a bookmark's address." }}</p>
            <a
              v-if="fine"
              :href="address"
              draggable="true"
              data-bookmark-link
              class="kf-hit inline-flex min-h-(--kf-control) items-center gap-2 rounded-md px-(--kf-px) text-(length:--kf-control-text) font-medium text-ink ring ring-inset ring-edge hover:bg-sunken"
              @click.prevent
            >
              <AppIcon name="lucide:bookmark" class="size-(--kf-icon)" aria-hidden="true" />
              Send to Kung Food
            </a>
          </div>
        </li>
        <li class="flex gap-3">
          <span aria-hidden="true" class="w-3 font-heading text-2xl leading-6 font-extrabold text-(--kf-cook-text)">2</span>
          <p data-step>Open a recipe on any site.</p>
        </li>
        <li class="flex gap-3">
          <span aria-hidden="true" class="w-3 font-heading text-2xl leading-6 font-extrabold text-(--kf-cook-text)">3</span>
          <p data-step>Press the bookmark, then Get the recipe.</p>
        </li>
      </ol>
      <p role="status" class="text-sm text-ink-muted" data-bookmark-not-copied>{{ shown ? 'The code could not be copied. It is selected: copy it yourself.' : '' }}</p>
      <div ref="code">
        <AppField v-if="shown" label="Code" :model-value="address" readonly autocomplete="off" :input-attrs="{ 'data-bookmark-code': '' }" />
      </div>
    </div>
    <template #foot>
      <AppButton variant="secondary" class="mr-auto" :label="fine ? 'Copy the code instead' : 'Copy the code'" data-bookmark-copy @click="copy" />
    </template>
  </AppSidePanel>
</template>
