import globals from 'globals'
import tseslint from 'typescript-eslint'
import pluginVue from 'eslint-plugin-vue'

export default tseslint.config(
  { ignores: ['dist/**', 'node_modules/**', 'src/api/generated/**'] },
  ...tseslint.configs.recommended,
  ...pluginVue.configs['flat/essential'],
  {
    files: ['**/*.vue'],
    languageOptions: { parserOptions: { parser: tseslint.parser } },
  },
  {
    files: ['src/**/*.{ts,vue}'],
    rules: {
      'no-restricted-imports': [
        'error',
        {
          patterns: [
            {
              group: ['@nuxt/ui', '@nuxt/ui/*'],
              message: 'Import Nuxt UI only from src/ui/. Wrap the component there.',
            },
            {
              group: ['@iconify/*', '@iconify-json/*'],
              message: 'Icons come from src/ui/. Use AppIcon, and add the name to src/ui/icons.ts.',
            },
            {
              group: ['sortablejs'],
              message: 'Import SortableJS only from src/ui/. Use AppSortable.',
            },
          ],
        },
      ],
      'vue/no-undef-components': 'error',
    },
  },
  {
    files: ['src/ui/**/*.{ts,vue}'],
    rules: { 'no-restricted-imports': 'off' },
  },
  {
    files: ['scripts/**/*.mjs', 'vite.config.ts', 'openapi-ts.config.ts'],
    languageOptions: { globals: globals.node },
  },
)
