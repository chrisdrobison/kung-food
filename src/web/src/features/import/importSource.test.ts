import { beforeEach, describe, expect, it, vi } from 'vitest'

const startFileImport = vi.fn()

vi.mock('@/api', async (importOriginal) => ({ ...(await importOriginal<typeof import('@/api')>()), startFileImport }))
vi.mock('@/features/household/useHouseholdStore', () => ({ useHouseholdStore: () => ({ resolve: async () => 'household-1' }) }))

const { fileMaxBytes, getFileRefusal, paprikaMaxBytes, startFileImportOf } = await import('./importSource')

const makeFile = (name: string, size: number) => {
  const made = new File(['x'], name)
  Object.defineProperty(made, 'size', { value: size })
  return made
}

describe('which files can be imported', () => {
  it('allows a PDF, a Word .docx file or a photo, whatever the case of its extension', () => {
    expect(getFileRefusal(makeFile('stew.pdf', 10))).toBeUndefined()
    expect(getFileRefusal(makeFile('Stew.DOCX', 10))).toBeUndefined()
    for (const name of ['card.jpg', 'card.JPEG', 'card.png', 'card.HEIC', 'card.heif']) expect(getFileRefusal(makeFile(name, 10))).toBeUndefined()
    expect(getFileRefusal(makeFile('card.gif', 10))).toContain('Choose a PDF')
  })

  it('asks for a file when there is none', () => {
    expect(getFileRefusal(null)).toBe('Choose a PDF, a Word .docx file, a photo or a Paprika .paprikarecipes file.')
  })

  it.each(['stew.doc', 'stew.txt', 'stew', 'stew.pdf.exe', 'pdf'])('refuses %s as the wrong type', (name) => {
    expect(getFileRefusal(makeFile(name, 10))).toBe('Choose a PDF, a Word .docx file, a photo or a Paprika .paprikarecipes file. Save an old .doc file as .docx or PDF first.')
  })

  it('treats a lone .paprikarecipe like an export', () => {
    expect(getFileRefusal(makeFile('Lentil Soup.paprikarecipe', paprikaMaxBytes))).toBeUndefined()
    expect(getFileRefusal(makeFile('Lentil Soup.paprikarecipe', paprikaMaxBytes + 1))).toBe('This file is larger than 50 MB. Choose a smaller one.')
  })

  it('allows a Paprika file up to 50 MB and refuses one byte more', () => {
    expect(paprikaMaxBytes).toBe(50 * 1024 * 1024)
    expect(getFileRefusal(makeFile('library.paprikarecipes', 10))).toBeUndefined()
    expect(getFileRefusal(makeFile('Library.PaprikaRecipes', paprikaMaxBytes))).toBeUndefined()
    expect(getFileRefusal(makeFile('library.paprikarecipes', paprikaMaxBytes + 1))).toBe('This file is larger than 50 MB. Choose a smaller one.')
    expect(getFileRefusal(makeFile('library.paprikarecipes', fileMaxBytes + 1))).toBeUndefined()
  })

  it('refuses an empty file', () => {
    expect(getFileRefusal(makeFile('stew.pdf', 0))).toBe('This file is empty. Choose a different one.')
  })

  it('allows exactly 10 MB and refuses one byte more', () => {
    expect(fileMaxBytes).toBe(10 * 1024 * 1024)
    expect(getFileRefusal(makeFile('stew.pdf', fileMaxBytes))).toBeUndefined()
    expect(getFileRefusal(makeFile('stew.pdf', fileMaxBytes + 1))).toBe('This file is larger than 10 MB. Choose a smaller one.')
  })
})

describe('starting an import of a file', () => {
  beforeEach(() => {
    startFileImport.mockReset()
  })

  it('sends the file to the household and answers with the queued import', async () => {
    const queued = { id: 'import-1', state: 'Queued' }
    startFileImport.mockResolvedValue({ data: queued })
    const chosen = makeFile('stew.pdf', 10)

    expect(await startFileImportOf(chosen)).toBe(queued)
    expect(startFileImport).toHaveBeenCalledWith({ path: { householdId: 'household-1' }, body: { file: chosen } })
  })

  it('lets a refusal reach the caller', async () => {
    startFileImport.mockRejectedValue(new Error('refused'))

    await expect(startFileImportOf(makeFile('stew.pdf', 10))).rejects.toThrow('refused')
  })
})
