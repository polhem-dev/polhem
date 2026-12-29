# Documentation website hosting

The documentation website is `website/`, a Docusaurus site built from the public documents under `docs/`. It is
published to GitHub Pages at <https://docs.polhem.dev/polhem/>.

`website/` holds no documents. `website/scripts/sync-docs.mjs` copies `docs/en` and `docs/zh-TW` into the site before
every start and build; its header lists what it changes on the way and how the docs sidebar follows `docs/en/README.md`.
A document is changed under `docs/`, never in the copy.

## Versions

The site shows one version of the documents, the latest release, at `/docs`, so a reader sees the documents of the
packages on NuGet; there is no version menu. The current documents of `main` are built as well, at `/docs/next` under a
banner saying they are unreleased; one footer link, "Unreleased documents", leads to them, and every other link of the
site goes to the release. Nothing of the release is committed:
`website/scripts/sync-versions.mjs` extracts the release tag's files and runs `sync-docs.mjs` over its `docs/`, writing
the folders Docusaurus reads versions from. Its header says how many releases are listed, how they are chosen, and the
environment variable that turns it on; without it (`npm start`, a plain `npm run build`) the site has only the current
documents, at `/docs`. Listing more than one release brings back a version menu of the releases; the versions get their
labels, paths and banners in `website/docusaurus.config.js`.

The site's own code always comes from `main`, also where a tag holds a copy of `website/`: a released version is its
tag's documents shown in the current site. A change to the site that it does not build with fails the pull request
check. Only the current documents have "Edit this page", and the search plugin writes an index for each version.

## The API reference

The API pages under `/api` are generated from the XML documentation comments of the packages under `src/`, also before
every start and build. `website/scripts/sync-api.mjs` runs `docfx metadata`, pinned in `.config/dotnet-tools.json` and
restored by the script, and turns its markdown into one page per public type, grouped by package; its header says what
it changes on the way and which projects count as packages. A page is changed in the XML documentation comment, never in
the generated copy.

There is one reference, built from `main`, while the documents at `/docs` are the release's. It can therefore contain
members that are not released yet; its index and each package page say so.

docfx reads the projects with the .NET SDK, so building the site needs the SDK of `global.json` as well as Node. It does
not build the projects. The reference is English only: the `api` docs instance is built in the English locale alone,
and the other locales' API menu item links to the English pages (`website/docusaurus.config.js`).

## Pages for language models

The build also writes `llms.txt` and `llms-full.txt` at the root of each locale (`/polhem/llms.txt`,
`/polhem/zh-TW/llms.txt`), `llms-api.txt` for the English-only API reference (`/polhem/llms-api.txt`), and a markdown
copy of every page next to its HTML (`/polhem/docs/getting-started.md`). `llms.txt` and `llms-full.txt` cover the
documents at `/docs`, the latest release; the unreleased ones have an index of their own, `llms-next.txt`. They come
from `docusaurus-plugin-llms`, configured in `website/docusaurus.config.js`, which says what each file lists. They are
build output, like the rest of `website/build`.

The summary of each page in `llms.txt`, and its meta description, is the `description` front matter that
`website/scripts/descriptions.mjs` gives every generated page; its header says which paragraph it takes.

## Search

Search runs in the browser with `@easyops-cn/docusaurus-search-local`, over an index each locale's build writes next to
the pages (`search-index-*.json`); nothing is sent to a search service. Its options, and why the documents and the API
have an index each, are in `website/docusaurus.config.js`.

Algolia DocSearch, with its Ask AI chat, could replace it. It is free for open-source documentation, but its crawler only
indexes a domain the project has verified, which `docs.polhem.dev` makes possible.

## Building it locally

```bash
cd website
npm ci
npm start              # English, with live reload; npm run start:zh-TW for Traditional Chinese
npm run build          # both locales into website/build, only the current documents, at /docs
DOCS_VERSIONS=true npm run build   # with the release, as CI builds the site; needs the release tags
```

`npm start` serves one locale at a time, so the language menu only works on a built site (`npm run serve`, or the
`docs-website` entry of `.claude/launch.json`).

## Overridden dependencies

`overrides` in `website/package.json` replaces versions that have known vulnerabilities and that Docusaurus or a plugin
still asks for. All of them run only while the site is built or previewed, except `katex`, which `mermaid` loads in the
reader's browser when a diagram contains a formula. Most of the overrides cross a version that the dependent package does
not declare support for, so after changing one, build the site, compare it with a build of the old versions, look at a
page with a diagram and at the search, and check that `npm start` still reloads after an edit.

- Remove an override when `npm ls <package>` shows a patched version without it.
- `uuid` is overridden only below `sockjs`, because `mermaid` uses a newer major version.
- `domutils` is not overridden, so its alerts stay open. Its patched version, 4.1, no longer exports `isTag`, which
  `cheerio-select` 2.1.0 calls, and the build fails. It parses only the pages this repository generates.

## Workflows

| Workflow | When | What |
|----------|------|------|
| `docs-check.yml`, job `website` | every pull request, the merge queue and every push to `main` | builds the site, the API reference and the release included; a broken link or anchor fails it |
| `docs-website.yml` | a push to `main` that changes what the site is built from (the `paths` of the workflow), after `nuget-publish.yml` succeeds (a release becomes the version at `/docs`), or by hand | builds the site with the full history (for the last-updated dates and the release tags) and deploys it |

## Repository settings

These live in the repository's settings, not in a file, so they are recorded here.

| Setting | Value | Why |
|---------|-------|-----|
| Settings > Pages > Source | GitHub Actions | `docs-website.yml` uploads the built site; nothing is committed to a `gh-pages` branch |
| Settings > Environments > `github-pages` | created by GitHub when Pages is enabled; deploys only from `main` | `docs-website.yml` deploys to it. A run on a tag would be refused, which is why a release redeploys through `workflow_run`, which runs on `main` |

## The shared domain

`docs.polhem.dev` belongs to the organization's own site, the repository `polhem-dev/polhem-dev.github.io`: a DNS `CNAME`
record points the name to `polhem-dev.github.io`, and the custom domain is set in the Pages settings of that repository.
GitHub then serves every project site of the organization that has no domain of its own under it, at the name of its
repository, which is why `baseUrl` is `/polhem/`.

Do not set a custom domain in this repository. The site would leave the shared address.

GitHub redirects the old `polhem-dev.github.io/polhem/` addresses.
