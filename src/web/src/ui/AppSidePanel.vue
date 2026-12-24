<script setup lang="ts">
import { computed, ref, useSlots, useTemplateRef, watch } from 'vue'
import USlideover from '@nuxt/ui/components/Slideover.vue'
import { useMediaQuery } from './useMediaQuery'
import { usePublishedRootProperty } from './usePublishedRootProperty'

const open = defineModel<boolean>('open', { default: false })

const props = defineProps<{
  title: string
  /** A line under the title. */
  description?: string
  descriptionTone?: 'bad' | 'caution' | 'muted'
  /** From 80rem the panel stands beside the page, which makes room for it and stays in use. */
  beside?: boolean
  portal?: string
  /** Names what the panel shows; when it changes, the panel starts at the top again. */
  contentKey?: string
  /** Where focus goes when the panel closes, instead of back to what opened it; return nothing to use the default. */
  focusAfterClose?: () => Pick<HTMLElement, 'focus'> | null | undefined
}>()

const desktop = useMediaQuery('(min-width: 64rem)')
const wide = useMediaQuery('(min-width: 80rem)')

// Fixed at opening: Reka remounts the content when `modal` changes, and what was typed in it would be lost.
const standsBeside = ref(false)
let opener: Element | null = null
watch(
  open,
  (now) => {
    if (!now) return
    standsBeside.value = !!props.beside && wide.value
    opener = document.activeElement
  },
  { immediate: true },
)

// The widths repeat `lg:w-110` and `xl:w-88` below, for what stands next to the panel.
usePublishedRootProperty('--kf-panel-width', () => (!open.value || !desktop.value ? null : standsBeside.value && wide.value ? '22rem' : '27.5rem'))
usePublishedRootProperty('--kf-panel-room', () => (open.value && desktop.value && standsBeside.value ? '22rem' : null))

const top = useTemplateRef<HTMLElement>('top')
watch(
  () => props.contentKey,
  () => {
    if (top.value?.parentElement) top.value.parentElement.scrollTop = 0
  },
  { flush: 'post' },
)

/** Sends focus back to the opener, unless the member has moved it to the page beside the panel. */
function returnFocus(event: Event) {
  const active = document.activeElement
  const onPage = active && active !== document.body && !(event.target as Element).contains(active)
  if (standsBeside.value && onPage) return event.preventDefault()
  const target = props.focusAfterClose?.() ?? (opener instanceof HTMLElement && opener !== document.body && opener.isConnected ? opener : null)
  if (!target) return
  event.preventDefault()
  target.focus()
}

const descriptionTones = { bad: 'font-semibold text-tone-bad-ink', caution: 'font-semibold text-tone-caution-ink', muted: 'text-ink-muted' }

const slots = useSlots()

const content = computed(() => ({
  onCloseAutoFocus: returnFocus,
  onInteractOutside: (event: Event) => {
    if (standsBeside.value) event.preventDefault()
  },
  // Reka keeps Tab going round inside its content; beside the page Tab has to be able to leave.
  onKeydownCapture: (event: KeyboardEvent) => {
    if (standsBeside.value && event.key === 'Tab') event.stopPropagation()
  },
}))

const ui = computed(() => ({
  overlay: 'bg-[rgb(19_26_22/0.4)]',
  content: [
    'divide-y-0',
    desktop.value
      ? 'w-110 max-w-none sm:max-w-none sm:ring-0 shadow-[-18px_0_50px_rgb(19_26_22/0.22)] sm:shadow-[-18px_0_50px_rgb(19_26_22/0.22)]'
      : 'mx-auto max-h-[90dvh] max-w-xl rounded-t-[1.125rem]',
    standsBeside.value ? 'xl:w-88 xl:border-l xl:border-line xl:shadow-none sm:xl:shadow-none' : '',
  ].join(' '),
  header: [
    'flex min-h-0 items-center gap-2.5 p-0 pr-3 pb-2.5 pl-5 sm:p-0 sm:pr-3 sm:pb-2.5 sm:pl-5',
    slots.picture ? 'relative pt-41 sm:pt-41' : 'pt-5.5 sm:pt-5.5',
  ].join(' '),
  wrapper: 'mr-auto min-w-0',
  title: 'font-heading text-[1.625rem] leading-[1.12] font-bold break-words',
  description: ['mt-0.5 min-w-0 text-[0.9375rem] [overflow-wrap:anywhere]', descriptionTones[props.descriptionTone ?? 'muted']].join(' '),
  close: slots.picture
    ? 'absolute! top-3! end-3! z-10 size-11 justify-center rounded-full bg-surface text-ink shadow-md hover:bg-tint'
    : 'kf-hit relative! top-auto! end-auto! min-h-(--kf-control-sm) min-w-(--kf-control-sm) shrink-0 justify-center',
  body: 'p-0 px-5 pt-1 pb-[max(1.25rem,env(safe-area-inset-bottom))] sm:p-0 sm:px-5 sm:pt-1 sm:pb-[max(1.25rem,env(safe-area-inset-bottom))]',
  footer: 'flex-wrap justify-end gap-2 border-t border-line p-0 px-5 pt-3 pb-[max(0.75rem,env(safe-area-inset-bottom))] sm:p-0 sm:px-5 sm:pt-3 sm:pb-[max(0.75rem,env(safe-area-inset-bottom))]',
}))

// With a strip the footer is a column with no padding of its own, so the strip spans the panel.
const stripFooter = 'flex-col items-stretch gap-0 p-0 sm:p-0'
</script>

<template>
  <USlideover
    v-model:open="open"
    :title="title"
    :description="description"
    :side="desktop ? 'right' : 'bottom'"
    :modal="!standsBeside"
    :overlay="!standsBeside"
    :portal="portal ?? true"
    :content="content"
    :ui="$slots.strip ? { ...ui, footer: stripFooter } : ui"
  >
    <template #actions>
      <span v-if="$slots.picture" class="absolute inset-x-0 top-0 block h-37.5 overflow-hidden max-lg:rounded-t-[1.125rem]" data-panel-picture>
        <slot name="picture" />
      </span>
      <slot name="actions" />
    </template>
    <template #body>
      <span ref="top" hidden />
      <slot />
    </template>
    <template v-if="$slots.foot || $slots.strip" #footer>
      <template v-if="$slots.strip">
        <div v-if="$slots.foot" class="flex flex-wrap justify-end gap-2 border-t border-line px-5 py-3">
          <slot name="foot" />
        </div>
        <div class="border-t border-line bg-tint px-5 pt-3 pb-[max(0.75rem,env(safe-area-inset-bottom))]" data-panel-strip>
          <slot name="strip" />
        </div>
      </template>
      <slot v-else name="foot" />
    </template>
  </USlideover>
</template>
