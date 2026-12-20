import type * as Preset from '@docusaurus/preset-classic';
import type { Config } from '@docusaurus/types';
import type { ScalarOptions } from '@scalar/docusaurus';
import { themes as prismThemes } from 'prism-react-renderer';

const repository = 'https://github.com/chrisdrobison/kung-food';
const scalarVersion = '1.89.0';

const config: Config = {
  title: 'Kung Food',
  tagline: 'Every recipe you own, in one place that cooks with you.',
  favicon: 'img/logo.svg',

  url: 'https://kungfood.dev',
  baseUrl: '/',
  trailingSlash: false,

  onBrokenLinks: 'throw',
  onBrokenAnchors: 'throw',
  markdown: {
    mermaid: true,
    hooks: {
      onBrokenMarkdownLinks: 'throw',
      onBrokenMarkdownImages: 'throw',
    },
  },

  i18n: {
    defaultLocale: 'en',
    locales: ['en'],
  },

  // The API document for /api, written by scripts/prepare-api-reference.mjs.
  staticDirectories: ['static', 'vendor'],

  presets: [
    [
      'classic',
      {
        docs: {
          sidebarPath: './sidebars.ts',
          editUrl: `${repository}/edit/main/doc/site/`,
        },
        blog: false,
        theme: {
          customCss: './src/css/custom.css',
        },
      } satisfies Preset.Options,
    ],
  ],

  plugins: [
    [
      '@scalar/docusaurus',
      {
        label: 'API reference',
        route: '/api',
        cdn: `https://cdn.jsdelivr.net/npm/@scalar/api-reference@${scalarVersion}/dist/browser/standalone.js`,
        configuration: {
          url: '/openapi.json',
          hideTestRequestButton: true,
          hideClientButton: true,
          hideOpenInAiLinks: true,
          showDeveloperTools: 'never',
          telemetry: false,
          withDefaultFonts: false,
          agent: { disabled: true },
          mcp: { disabled: true },
        },
      } satisfies ScalarOptions,
    ],
  ],

  themes: [
    '@docusaurus/theme-mermaid',
    [
      '@easyops-cn/docusaurus-search-local',
      {
        hashed: true,
        indexBlog: false,
        docsRouteBasePath: '/docs',
      },
    ],
  ],

  themeConfig: {
    colorMode: {
      respectPrefersColorScheme: true,
    },
    navbar: {
      title: 'Kung Food',
      logo: {
        alt: 'Kung Food',
        src: 'img/logo.svg',
      },
      items: [
        { type: 'docSidebar', sidebarId: 'docs', position: 'left', label: 'Docs' },
        { href: repository, label: 'GitHub', position: 'right' },
      ],
    },
    footer: {
      links: [
        {
          title: 'Docs',
          items: [
            { label: 'Introduction', to: '/docs/intro' },
            { label: 'Self-hosting', to: '/docs/self-hosting' },
            { label: 'Connect Claude or ChatGPT', to: '/docs/connect' },
            { label: 'Architecture', to: '/docs/architecture' },
            { label: 'Contributing', to: '/docs/contributing' },
            { label: 'Testing', to: '/docs/testing' },
            { label: 'API reference', to: '/api' },
          ],
        },
        {
          title: 'Project',
          items: [
            { label: 'GitHub', href: repository },
            { label: 'Issues', href: `${repository}/issues` },
            { label: 'License (AGPL-3.0)', href: `${repository}/blob/main/LICENSE` },
          ],
        },
      ],
      copyright: `Kung Food is free software under the GNU AGPL v3.0.`,
    },
    // Colours come from custom.css, so diagrams follow the light and dark palettes.
    mermaid: {
      theme: { light: 'base', dark: 'base' },
      options: { fontFamily: 'Inter Variable, system-ui, sans-serif' },
    },
    prism: {
      theme: prismThemes.github,
      darkTheme: prismThemes.dracula,
      additionalLanguages: ['csharp', 'bash', 'powershell', 'json', 'yaml', 'gherkin'],
    },
  } satisfies Preset.ThemeConfig,
};

export default config;
