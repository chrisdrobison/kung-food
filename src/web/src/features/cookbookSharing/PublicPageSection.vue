<script setup lang="ts">
import { nextTick, ref, watch } from 'vue'
import { useOnline } from '@/features/export/useOnline'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { publicPageHeading, publicPageInfo, publicPageLine, turnOffQuestion, turnOffWarning } from './sharingText'
import { usePublicPage } from './usePublicPage'

const props = defineProps<{ cookbookId: string; active: boolean }>()

const online = useOnline()
const root = ref<HTMLElement | null>(null)
const asking = ref(false)
const { link, loaded, working, problem, announcement, load, turnOn, turnOff, copy, reset } = usePublicPage(props.cookbookId)
useErrorToast(() => (loaded.value ? problem.value : null))

watch(
  () => props.active,
  (now) => {
    if (now && online.value) void load()
    if (!now) {
      reset()
      asking.value = false
    }
  },
  { immediate: true },
)

async function turnOnAndShow() {
  await turnOn()
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-public-page-link]')?.focus()
}

async function confirmOff() {
  await turnOff()
  asking.value = false
  await nextTick()
  root.value?.querySelector<HTMLElement>('[data-public-page-on] [role="checkbox"]')?.focus()
}

/** The box shows what the server has, so a press only asks for the change. */
function handlePress(on: boolean) {
  if (on) void turnOnAndShow()
  else asking.value = true
}

const copyLink = () => copy(root.value?.querySelector<HTMLInputElement>('[data-public-page-link]') ?? null)
</script>

<template>
  <section ref="root" class="space-y-3 border-t border-line pt-4" aria-label="Public page" data-public-page>
    <p class="sr-only" role="status" aria-live="polite" data-public-page-announcement>{{ announcement }}</p>
    <div data-public-page-on>
      <AppCheckbox
        :label="publicPageHeading"
        :model-value="!!link"
        :disabled="!online || !loaded || working"
        :describedby="online ? undefined : 'cookbook-share-offline'"
        @update:model-value="handlePress"
      />
      <div class="flex items-center gap-1">
        <p class="text-ink-muted">{{ publicPageLine }}</p>
        <AppInfo label="About the public page"><p>{{ publicPageInfo }}</p></AppInfo>
      </div>
    </div>

    <AppAlert v-if="problem && !loaded" data-public-page-problem>{{ problem }}</AppAlert>

    <div v-if="link" class="space-y-3" data-public-page-made>
      <AppField label="Public link" :model-value="link" readonly autocomplete="off" :input-attrs="{ 'data-public-page-link': '' }" />
      <div class="flex flex-wrap gap-2">
        <AppButton variant="secondary" label="Copy link" data-public-page-copy @click="copyLink" />
        <AppButton variant="secondary" label="Open page" external new-tab :to="link" data-public-page-open />
      </div>
    </div>

    <AppDialog v-model:open="asking" :title="turnOffQuestion">
      <p data-public-page-warning>{{ turnOffWarning }}</p>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" @click="asking = false" />
        <AppButton variant="danger" label="Turn off" :loading="working" :disabled="!online" data-public-page-off-confirm @click="confirmOff" />
      </template>
    </AppDialog>
  </section>
</template>
