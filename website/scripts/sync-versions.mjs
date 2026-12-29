// Writes the released versions of the documents from the release tags.
//
// The site shows the RELEASES_LISTED most recent minor releases, newest first, each by its latest patch release
// (v1.16.0, ...); the newest is the default at /docs. They are written only when the environment variable DOCS_VERSIONS
// is `true` (or a count, to list another number of them): the deployment and the pull request check set it
// (.github/workflows/docs-*.yml). Without it the site has only the current documents, which is what `npm start` wants.
//
// The site itself always comes from the current checkout, also where a tag holds a copy of it: a released version is the
// `docs/` of its tag shown in the current site. This script extracts each tag's files into generated/versions/<tag>/ and
// runs sync-docs.mjs over them. Nothing it writes is tracked by git: versions.json, versioned_docs/, versioned_sidebars/
// and the zh-TW copies are rewritten on every run, and removed when DOCS_VERSIONS is not set. docusaurus.config.js reads
// versions.json to give each version its label and path. The API reference is generated for the current checkout alone.

import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const scriptsDir = path.dirname(fileURLToPath(import.meta.url));
const websiteDir = path.resolve(scriptsDir, '..');
const repoDir = path.resolve(websiteDir, '..');
const treesDir = path.join(websiteDir, 'generated', 'versions');
const zhDocsDir = path.join(websiteDir, 'i18n', 'zh-TW', 'docusaurus-plugin-content-docs');

const RELEASES_LISTED = 1;

const setting = process.env.DOCS_VERSIONS ?? '';
const count = setting === 'true' ? RELEASES_LISTED : Number(setting || '0');
if (!Number.isInteger(count) || count < 0) {
  throw new Error(`sync-versions: DOCS_VERSIONS must be true or a count, not "${setting}".`);
}

fs.rmSync(path.join(websiteDir, 'versions.json'), { force: true });
fs.rmSync(path.join(websiteDir, 'versioned_docs'), { recursive: true, force: true });
fs.rmSync(path.join(websiteDir, 'versioned_sidebars'), { recursive: true, force: true });
fs.rmSync(treesDir, { recursive: true, force: true });
if (fs.existsSync(zhDocsDir)) {
  for (const name of fs.readdirSync(zhDocsDir)) {
    if (name.startsWith('version-')) fs.rmSync(path.join(zhDocsDir, name), { recursive: true, force: true });
  }
}

if (count === 0) {
  console.log('sync-versions: DOCS_VERSIONS is not set, so the site has only the current documents.');
  process.exit(0);
}

const git = (args, encoding = 'utf8') =>
  execFileSync('git', args, { cwd: repoDir, encoding, maxBuffer: 1024 * 1024 * 1024 });

// The latest patch release of each minor release; a prerelease tag (v1.2.0-rc.1) is not listed.
const latest = new Map();
for (const tag of git(['tag', '--list', 'v*']).split('\n')) {
  const m = tag.match(/^v(\d+)\.(\d+)\.(\d+)$/);
  if (!m) continue;
  const [major, minor, patch] = m.slice(1).map(Number);
  const key = `${major}.${minor}`;
  if (!latest.has(key) || latest.get(key).patch < patch) latest.set(key, { tag, major, minor, patch });
}
const releases = [...latest.values()]
  .sort((a, b) => b.major - a.major || b.minor - a.minor)
  .slice(0, count);
if (releases.length === 0) throw new Error('sync-versions: no release tags; a shallow clone has none (fetch-depth: 0).');

for (const { tag } of releases) {
  const tree = path.join(treesDir, tag);
  fs.mkdirSync(tree, { recursive: true });
  execFileSync('tar', ['-x', '-C', tree], { input: git(['archive', '--format=tar', tag], 'buffer') });
  execFileSync(
    process.execPath,
    [path.join(scriptsDir, 'sync-docs.mjs'), '--version', tag.slice(1)],
    { stdio: 'inherit' },
  );
}

fs.writeFileSync(path.join(websiteDir, 'versions.json'), JSON.stringify(releases.map((r) => r.tag.slice(1)), null, 2));
console.log(`sync-versions: wrote ${releases.map((r) => r.tag).join(', ')}.`);
