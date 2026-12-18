// @ts-check
import { themes as prismThemes } from 'prism-react-renderer';

const repoUrl = 'https://github.com/polhem-dev/polhem';
const baseUrl = '/polhem/';

// The API reference (scripts/sync-api.mjs) is English only, so its docs instance is built in the English locale
// alone. Docusaurus sets this variable to the locale it is building.
const apiLocale = 'en';
const buildsApi = (process.env.DOCUSAURUS_CURRENT_LOCALE ?? apiLocale) === apiLocale;

/** @type {import('@docusaurus/types').Config} */
const config = {
  title: 'Polhem',
  tagline: 'A definition-driven .NET framework for enterprise applications',
  url: 'https://polhem-dev.github.io',
  // NOTE: the site is served from the repository's GitHub Pages path. When it moves to its own domain, this becomes
  // '/' and `url` the new origin; nothing else depends on the path.
  baseUrl,
  organizationName: 'polhem-dev',
  projectName: 'polhem',
  trailingSlash: false,

  onBrokenLinks: 'throw',
  onBrokenAnchors: 'throw',

  markdown: {
    // The documents are CommonMark written for GitHub, not MDX, so `.md` files are parsed as CommonMark.
    format: 'detect',
    mermaid: true,
    hooks: {
      onBrokenMarkdownLinks: 'throw',
      onBrokenMarkdownImages: 'throw',
    },
  },

  i18n: {
    defaultLocale: 'en',
    locales: ['en', 'zh-TW'],
    localeConfigs: {
      en: { label: 'English', htmlLang: 'en' },
      'zh-TW': { label: '繁體中文', htmlLang: 'zh-Hant-TW' },
    },
  },

  themes: ['@docusaurus/theme-mermaid'],

  plugins: buildsApi
    ? [
        [
          '@docusaurus/plugin-content-docs',
          {
            id: 'api',
            // Filled by scripts/sync-api.mjs from the XML documentation comments of the packages under src/.
            path: 'generated/api',
            routeBasePath: 'api',
            sidebarPath: './sidebars-api.js',
            numberPrefixParser: false,
          },
        ],
      ]
    : [],

  // The other locales have no API pages; their API menu item leaves for the English ones, and this sends an English
  // API page opened under another locale (from the language menu) to its English address.
  clientModules: ['./src/clientModules/apiLocaleRedirect.js'],

  presets: [
    [
      'classic',
      /** @type {import('@docusaurus/preset-classic').Options} */
      ({
        docs: {
          // Filled by scripts/sync-docs.mjs from docs/en; the zh-TW copy goes to i18n/zh-TW.
          path: 'generated/docs',
          routeBasePath: 'docs',
          sidebarPath: './sidebars.js',
          // "Edit this page" opens the source under docs/, not the generated copy.
          editUrl: ({ locale, docPath }) => `${repoUrl}/edit/main/docs/${locale}/${docPath}`,
          editLocalizedFiles: true,
          showLastUpdateTime: true,
          // The tutorial chapters are numbered in their file names (01-...). Keeping the number in the doc id and
          // the URL keeps both equal to the file name, which the sidebar and the links rely on.
          numberPrefixParser: false,
        },
        blog: false,
        theme: {
          customCss: './src/css/custom.css',
        },
      }),
    ],
  ],

  themeConfig:
    /** @type {import('@docusaurus/preset-classic').ThemeConfig} */
    ({
      navbar: {
        title: 'Polhem',
        items: [
          { type: 'docSidebar', sidebarId: 'tutorials', position: 'left', label: 'Tutorials' },
          { type: 'docSidebar', sidebarId: 'docs', position: 'left', label: 'Docs' },
          buildsApi
            ? { type: 'docSidebar', docsPluginId: 'api', sidebarId: 'api', position: 'left', label: 'API' }
            : // `pathname://` makes it a plain link to a page outside this locale's build; the locale's own base URL
              // would otherwise be put in front of it. Such a link counts as external, so `target` keeps it in the same
              // tab and `html` in place of `label` leaves out the external-link icon.
              { href: `pathname://${baseUrl}api`, autoAddBaseUrl: false, target: '_self', position: 'left', html: 'API' },
          { href: `${repoUrl}/tree/main/apps/Polhem.Northwind`, position: 'left', label: 'Samples' },
          { type: 'docSidebar', sidebarId: 'changelog', position: 'left', label: 'Changelog' },
          { type: 'localeDropdown', position: 'right' },
          { href: repoUrl, position: 'right', label: 'GitHub' },
        ],
      },
      footer: {
        style: 'light',
        links: [
          {
            title: 'Learn',
            items: [
              { label: 'Tutorials', to: '/docs/tutorials' },
              { label: 'Getting Started', to: '/docs/getting-started' },
              { label: 'Docs', to: '/docs' },
            ],
          },
          {
            title: 'Try',
            items: [
              { label: 'Live demo', href: 'https://polhem-northwind.onrender.com/' },
              { label: 'Northwind sample', href: `${repoUrl}/tree/main/apps/Polhem.Northwind` },
            ],
          },
          {
            title: 'Project',
            items: [
              { label: 'GitHub', href: repoUrl },
              { label: 'NuGet', href: 'https://www.nuget.org/packages?q=Polhem' },
            ],
          },
        ],
        copyright: 'MIT License.',
      },
      docs: {
        sidebar: { hideable: true },
      },
      prism: {
        theme: prismThemes.github,
        darkTheme: prismThemes.dracula,
        additionalLanguages: ['csharp', 'bash', 'json', 'powershell'],
      },
    }),
};

export default config;
