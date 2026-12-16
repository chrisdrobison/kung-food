import { h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { describe, expect, it } from 'vitest'
import { mountApp } from '@/test/mountApp'
import AppPhoto from './AppPhoto.vue'

const mountPhoto = (props: Record<string, unknown> = {}) =>
  mountApp(() => h(AppPhoto, { alt: 'Photo of soup', width: 300, height: 200, placeholder: 'data:image/bmp;base64,AAAA', ...props }))

describe('AppPhoto', () => {
  it('reserves the photo shape and paints the placeholder when there is no image yet', () => {
    const { root } = mountPhoto()

    const box = root.querySelector('[data-photo-box]')!
    expect(box.getAttribute('style')).toContain('aspect-ratio: 300 / 200')
    expect(box.getAttribute('style')).toContain('data:image/bmp;base64,AAAA')
    expect(root.querySelector('img')).toBeNull()
  })

  it('offers AVIF first, then WebP, then the plain image', () => {
    const { root } = mountPhoto({ avif: 'a.avif 100w', webp: 'a.webp 100w', src: 'a.webp', sizes: '100vw', lazy: true })

    const sources = [...root.querySelectorAll('source')]
    expect(sources.map((s) => s.getAttribute('type'))).toEqual(['image/avif', 'image/webp'])
    expect(sources[0]!.getAttribute('sizes')).toBe('100vw')
    expect(root.querySelector('img')!.getAttribute('loading')).toBe('lazy')
  })

  it('crops to a square when asked', () => {
    const { root } = mountPhoto({ src: 'a.webp', square: true })

    expect(root.querySelector('[data-photo-box]')!.getAttribute('style')).toContain('aspect-ratio: 1 / 1')
    expect(root.querySelector('img')!.className).toContain('object-cover')
  })

  it('falls back to the placeholder when the image cannot be fetched', async () => {
    const wrapper = mountPhoto({ src: 'a.webp' })

    wrapper.root.querySelector('img')!.dispatchEvent(new Event('error'))
    await flushPromises()

    expect(wrapper.root.querySelector('img')).toBeNull()
    expect(wrapper.root.querySelector('[data-photo-box]')!.getAttribute('style')).toContain('data:image/bmp')
  })

  it('fills the box its parent gives it, cropped', () => {
    const { root } = mountPhoto({ src: 'a.webp', fill: true })
    expect(root.querySelector('[data-photo-box]')!.className).toContain('size-full')
    expect(root.querySelector('img')!.className).toContain('object-cover')
  })
})
