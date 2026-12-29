// @ts-check
import fs from 'node:fs';
import { themes as prismThemes } from 'prism-react-renderer';

const repoUrl = 'https://github.com/polhem-dev/polhem';
const siteUrl = 'https://docs.polhem.dev';
const baseUrl = '/polhem/';

// The order of the documents of one version in an llms file: the index, getting started and the tutorials first, the
// release notes last.
const llmsOrder = (docsDir) => [
  `${docsDir}/README.md`,
  `${docsDir}/getting-started/**`,
  `${docsDir}/tutorials/**`,
  `${docsDir}/!(changelogs)/**`,
];

// The API reference (scripts/sync-api.mjs) is English only, so its docs instance is built in the English locale
// alone. Docusaurus sets this variable to the locale it is building.
const apiLocale = 'en';
const buildsApi = (process.env.DOCUSAURUS_CURRENT_LOCALE ?? apiLocale) === apiLocale;

// The released versions of the documents, newest first, written by scripts/sync-versions.mjs from the release tags (none
// unless DOCS_VERSIONS is set; the site lists the latest release only). The latest release is the default at /docs, so
// a reader sees the documents of the packages on NuGet. The current documents of main, which may describe what is not
// released yet, are built too, at /docs/next under a banner that says so; one footer link leads to them, and they are not
// offered in a version menu. An older release, when more are listed, is at /docs/<major.minor> under a
// banner that says it is an older version. Without releases the current documents are the only version, at /docs.
const versionsFile = new URL('./versions.json', import.meta.url);
const releases = fs.existsSync(versionsFile) ? JSON.parse(fs.readFileSync(versionsFile, 'utf8')) : [];
const latestRelease = releases[0];
const releasePath = (name) => (name === latestRelease ? '' : name.split('.').slice(0, 2).join('.'));
const docsVersions = {
  current: { label: 'Next' },
  ...Object.fromEntries(
    releases.map((name) => [
      name,
      name === latestRelease
        ? { label: name, banner: 'none' }
        : { label: name, path: releasePath(name), banner: 'unmaintained' },
    ]),
  ),
};
// Where the current documents are served, relative to the base URL.
const currentDocsRoute = latestRelease ? 'docs/next' : 'docs';
// The folder of the documents served at /docs, which llms.txt and llms-full.txt list.
const defaultDocsDir = latestRelease ? `versioned_docs/version-${latestRelease}` : 'generated/docs';

/** @type {import('@docusaurus/types').Config} */
const config = {
  title: 'Polhem',
  tagline: 'A definition-driven .NET framework for enterprise applications',
  url: siteUrl,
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

  themes: [
    '@docusaurus/theme-mermaid',
    // Search runs in the browser, over an index each locale's build writes (search-index*.json). The documents and the
    // API reference have an index each: the API's is several times larger, and a reader of the documents should not
    // download it to search them. A page searches the index of its own part of the site, and "See all results" both;
    // a page outside them (the home page) searches both. The API pages exist in the English build only.
    [
      '@easyops-cn/docusaurus-search-local',
      {
        hashed: true,
        indexBlog: false,
        docsRouteBasePath: ['docs', 'api'],
        language: ['en', 'zh'],
        explicitSearchResultPath: true,
        searchContextByPaths: [
          { label: { en: 'Docs', 'zh-TW': '文件' }, path: 'docs' },
          { label: 'API', path: 'api' },
        ],
        useAllContextsWithNoSearchContext: true,
      },
    ],
  ],

  plugins: [
    ...(buildsApi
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
      : []),
    // llms.txt (an index of the pages), llms-full.txt (the documents in one file) and a markdown copy of every page
    // next to its HTML (/docs/<page>.md), for language models. Each locale gets its own under its base URL. The API
    // reference has a separate index, llms-api.txt: listing each of its types in llms.txt would bury the documents, so
    // llms.txt lists only the package pages, which link to their types.
    [
      'docusaurus-plugin-llms',
      {
        // llms.txt and llms-full.txt are the documents served at /docs, the latest release, so a language model reads
        // what the packages on NuGet do. The plugin writes the markdown copy of a page only when an llms file lists it, so
        // every other version gets an index of its own, llms-next.txt for the current documents and
        // llms-<major.minor>.txt for an older release, and "Copy page" works on every version.
        docsDir: [
          { path: 'generated/docs', routeBasePath: currentDocsRoute, label: 'Docs' },
          ...releases.map((name) => ({
            path: `versioned_docs/version-${name}`,
            routeBasePath: ['docs', releasePath(name)].filter(Boolean).join('/'),
            label: name,
          })),
          ...(buildsApi ? [{ path: 'generated/api', routeBasePath: 'api', label: 'API' }] : []),
        ],
        generateMarkdownFiles: true,
        generateLLMsTxt: false,
        generateLLMsFullTxt: false,
        customLLMFiles: [
          {
            filename: 'llms.txt',
            ...(latestRelease ? { description: `The documents of Polhem ${latestRelease}, the latest release.` } : {}),
            includePatterns: [`${defaultDocsDir}/**`, ...(buildsApi ? ['generated/api/index.md', 'generated/api/*/index.md'] : [])],
            orderPatterns: llmsOrder(defaultDocsDir),
            fullContent: false,
            rootContent: buildsApi
              ? `Every type of the API reference is listed in [llms-api.txt](${siteUrl}${baseUrl}llms-api.txt).`
              : `The API reference is in English: [llms-api.txt](${siteUrl}${baseUrl}llms-api.txt).`,
          },
          {
            filename: 'llms-full.txt',
            ...(latestRelease ? { description: `The documents of Polhem ${latestRelease}, the latest release.` } : {}),
            includePatterns: [`${defaultDocsDir}/**`],
            ignorePatterns: [`${defaultDocsDir}/changelogs/**`],
            orderPatterns: llmsOrder(defaultDocsDir),
            fullContent: true,
          },
          ...(latestRelease
            ? [
                {
                  filename: 'llms-next.txt',
                  title: 'Polhem, unreleased',
                  description: 'The documents of the main branch, which may describe what is not released yet.',
                  includePatterns: ['generated/docs/**'],
                  orderPatterns: llmsOrder('generated/docs'),
                  fullContent: false,
                },
              ]
            : []),
          ...releases.slice(1).map((name) => ({
            filename: `llms-${name.split('.').slice(0, 2).join('.')}.txt`,
            title: `Polhem ${name}`,
            description: `The documents of Polhem ${name}.`,
            includePatterns: [`versioned_docs/version-${name}/**`],
            orderPatterns: llmsOrder(`versioned_docs/version-${name}`),
            fullContent: false,
          })),
          ...(buildsApi
            ? [
                {
                  filename: 'llms-api.txt',
                  title: 'Polhem API reference',
                  description:
                    'The public types of each Polhem package, generated from their XML documentation comments. Built from the main branch, so it can contain members that are not released yet.',
                  includePatterns: ['generated/api/**'],
                  fullContent: false,
                },
              ]
            : []),
        ],
      },
    ],
  ],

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
          // "Edit this page" opens the source under docs/, not the generated copy. An older version cannot be edited.
          editUrl: ({ version, locale, docPath }) =>
            version === 'current' ? `${repoUrl}/edit/main/docs/${locale}/${docPath}` : undefined,
          editLocalizedFiles: true,
          showLastUpdateTime: true,
          // The tutorial chapters are numbered in their file names (01-...). Keeping the number in the doc id and
          // the URL keeps both equal to the file name, which the sidebar and the links rely on.
          numberPrefixParser: false,
          lastVersion: latestRelease ?? 'current',
          versions: docsVersions,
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
          // A plain link, not the tutorials sidebar: a sidebar item looks for it in the version of the page, and a
          // release from before the tutorials were written has none.
          { to: '/docs/tutorials', activeBaseRegex: '/docs/tutorials(/|$)', position: 'left', label: 'Tutorials' },
          { type: 'docSidebar', sidebarId: 'docs', position: 'left', label: 'Docs' },
          buildsApi
            ? { type: 'docSidebar', docsPluginId: 'api', sidebarId: 'api', position: 'left', label: 'API' }
            : // `pathname://` makes it a plain link to a page outside this locale's build; the locale's own base URL
              // would otherwise be put in front of it. Such a link counts as external, so `target` keeps it in the same
              // tab and `html` in place of `label` leaves out the external-link icon.
              { href: `pathname://${baseUrl}api`, autoAddBaseUrl: false, target: '_self', position: 'left', html: 'API' },
          { href: `${repoUrl}/tree/main/samples`, position: 'left', label: 'Samples' },
          { type: 'docSidebar', sidebarId: 'changelog', position: 'left', label: 'Changelog' },
          { type: 'search', position: 'right' },
          // Only the releases are offered; the current documents are reached through the footer.
          ...(releases.length > 1
            ? [{ type: 'docsVersionDropdown', position: 'right', dropdownActiveClassDisabled: true, versions: releases }]
            : []),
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
              // Without releases the current documents are the ones at /docs.
              ...(latestRelease ? [{ label: 'Unreleased documents', to: `/${currentDocsRoute}` }] : []),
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
