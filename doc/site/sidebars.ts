import type { SidebarsConfig } from '@docusaurus/plugin-content-docs';

const sidebars: SidebarsConfig = {
  docs: [
    'intro',
    'install',
    {
      type: 'category',
      label: 'Self-hosting',
      link: { type: 'doc', id: 'self-hosting/index' },
      items: [
        'self-hosting/compose',
        'self-hosting/helm',
        'self-hosting/proxy',
        'self-hosting/backups-and-upgrades',
        {
          type: 'category',
          label: 'Admin',
          link: { type: 'doc', id: 'self-hosting/admin/index' },
          items: ['self-hosting/admin/accounts', 'self-hosting/admin/households', 'self-hosting/admin/sign-ups', 'self-hosting/admin/storage'],
        },
        'self-hosting/without-compose',
      ],
    },
    {
      type: 'category',
      label: 'Configuration',
      link: { type: 'doc', id: 'configuration/index' },
      items: ['configuration/reference'],
    },
    'connect',
    'architecture',
    'contributing',
    'testing',
    { type: 'link', label: 'API reference', href: '/api' },
  ],
};

export default sidebars;
