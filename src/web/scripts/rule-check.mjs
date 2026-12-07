import { ESLint } from 'eslint'

const eslint = new ESLint()

const cases = [
  {
    name: 'script import of Nuxt UI in features/',
    filePath: 'src/features/bad/BadScript.ts',
    code: "import { useToast } from '@nuxt/ui/composables'\nexport const t = useToast\n",
    expectRule: 'no-restricted-imports',
  },
  {
    name: 'component import of Nuxt UI in features/',
    filePath: 'src/features/bad/BadImport.vue',
    code: "<script setup lang=\"ts\">\nimport UButton from '@nuxt/ui/components/Button.vue'\n</script>\n<template><UButton /></template>\n",
    expectRule: 'no-restricted-imports',
  },
  {
    name: 'auto-imported U component in a features/ template',
    filePath: 'src/features/bad/BadTemplate.vue',
    code: '<template><UButton label="x" /></template>\n',
    expectRule: 'vue/no-undef-components',
  },
  {
    name: 'Nuxt UI import inside ui/ is allowed',
    filePath: 'src/ui/GoodButton.vue',
    code: "<script setup lang=\"ts\">\nimport UButton from '@nuxt/ui/components/Button.vue'\n</script>\n<template><UButton /></template>\n",
    expectRule: null,
  },
]

let failed = false
for (const { name, filePath, code, expectRule } of cases) {
  const [result] = await eslint.lintText(code, { filePath })
  const rules = result.messages.map((m) => m.ruleId)
  const ok = expectRule ? rules.includes(expectRule) : result.errorCount === 0
  console.log(`${ok ? 'ok  ' : 'FAIL'} ${name}`)
  if (!ok) {
    failed = true
    console.log(JSON.stringify(result.messages, null, 2))
  }
}
process.exit(failed ? 1 : 0)
