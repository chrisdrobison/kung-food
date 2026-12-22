<script setup lang="ts">
import { nextTick, onMounted, ref } from 'vue'
import { useRoute } from 'vue-router'
import { useMediaQuery } from '@/layout/useMediaQuery'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import AppIcon from '@/ui/AppIcon.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { useAppToast } from '@/ui/useAppToast'
import { buildBookmarkAddress } from './importBookmark'

const route = useRoute()
const root = ref<HTMLElement | null>(null)
const fine = useMediaQuery('(any-pointer: fine)')
const address = buildBookmarkAddress(window.location.origin)
const toast = useAppToast()
const shown = ref(false)

async function copy() {
  try {
    await navigator.clipboard.writeText(address)
    shown.value = false
    toast.say('Copied.')
  } catch {
    shown.value = true
    await nextTick()
    root.value?.querySelector<HTMLInputElement>('[data-bookmark-code]')?.select()
  }
}

onMounted(async () => {
  if (route.hash !== '#bookmark') return
  await nextTick()
  root.value?.scrollIntoView()
})
</script>

<template>
  <section id="bookmark" ref="root" class="mt-8 max-w-3xl space-y-3" aria-labelledby="bookmark-heading" data-import-bookmark>
    <div class="flex items-center gap-1">
      <h2 id="bookmark-heading" class="text-lg font-semibold">Import from your browser</h2>
      <AppInfo label="About importing from your browser" data-bookmark-about>
        <p>For recipe sites that block Kung Food or that you have to sign in to. It takes the recipe from the page you have open in your browser.</p>
        <p>Pressing it opens Kung Food in a new tab. Nothing is sent until you press Import recipe there.</p>
      </AppInfo>
    </div>
    <p v-if="fine" data-bookmark-drag>Drag this to your bookmarks bar, then press it on any recipe page.</p>
    <p v-else data-bookmark-copy-only>Copy this code, save it as the address of a bookmark, then press that on any recipe page.</p>
    <div class="flex flex-wrap items-center gap-2">
      <a
        v-if="fine"
        :href="address"
        draggable="true"
        data-bookmark-link
        class="kf-hit inline-flex min-h-(--kf-control) items-center justify-center gap-2 rounded-md px-(--kf-px) text-(length:--kf-control-text) font-medium text-ink ring ring-inset ring-default hover:bg-sunken"
        @click.prevent
      >
        <AppIcon name="lucide:bookmark" class="size-(--kf-icon)" aria-hidden="true" />
        Import to Kung Food
      </a>
      <AppButton :variant="fine ? 'quiet' : 'secondary'" label="Copy the code" data-bookmark-copy @click="copy" />
      <span role="status" class="text-sm text-ink-muted" data-bookmark-not-copied>{{ shown ? 'The code could not be copied. It is selected: copy it yourself.' : '' }}</span>
    </div>
    <AppField v-if="shown" label="Code" :model-value="address" readonly autocomplete="off" :input-attrs="{ 'data-bookmark-code': '' }" />
  </section>
</template>
