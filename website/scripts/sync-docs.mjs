// Copies the public documents from docs/ at the repository root into the places Docusaurus reads, and writes the
// sidebars from the docs index.
//
// docs/ is the only source. Everything this script writes is ignored by git (see website/.gitignore) and rewritten on
// every run, so a change made to a copy is lost; change the document under docs/ instead.
//
// On the way the documents are adapted to the site:
//   - The translation header on the first line of a translation (`<!-- source: ... blob: ... -->`) is removed.
//     check-docs-i18n.sh needs it in the repository; the site does not.
//   - The language links at the start of the switch line under the title are removed: the site has its own
//     language menu, and the links would point to the other locale's copy, which this locale's build cannot see.
//   - A relative link that leaves docs/<language>/ (to wire-contracts/, maintainers/, a check script, a source file)
//     becomes a link to the file on GitHub, since the site only holds docs/.
//
//   - A snippet link (a line holding only a link titled "snippet") becomes the code it points to; see snippets.mjs.
//   - The page gets a `description` front matter from its first paragraph of prose; see descriptions.mjs.
//   - In a tutorial chapter (a document under tutorials/ other than its README.md), the first line under the title
//     says how long the chapter takes and where its complete code is, as parts separated by " · ". It becomes a row
//     of labels; a chapter without it fails the build.
//
// The docs sidebar follows the numbered sections of docs/en/README.md: each section becomes a category holding the
// documents its table links to, in order, and the category labels of the other languages come from the numbered
// sections of their own README.md, matched by position. A document the index does not list is put in a last category
// and reported, so the index and the site do not drift apart unnoticed.
//
// With `--version <name>` it writes a released version of the documents instead, for the site's default: it reads the
// files of the release tag v<name>, which scripts/sync-versions.mjs has extracted into generated/versions/v<name>/, and
// the output goes to the folders Docusaurus reads a version <name> from (versioned_docs/, versioned_sidebars/ and the
// zh-TW copies), with the links that leave docs/ pointing to GitHub at the tag and the last-updated dates read from the
// tag's history.
//
// The documents under tutorials/ have a sidebar of their own, reached from the Tutorials item of the navbar. The
// index lists them like any others: the first link of their section names the series and opens its README.md, the
// following links are the chapters, and the link texts become the labels, in each language from its own index.

import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';
import { withDescription } from './descriptions.mjs';
import { expandSnippets } from './snippets.mjs';

const websiteDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const gitDir = path.resolve(websiteDir, '..');
const { values: options } = parseArgs({ options: { version: { type: 'string' } } });

// The release tag to read, or undefined for the working tree. The argument only selects one of the extracted trees, so
// no text from the command line reaches a path or a git command.
function findReleaseTag(name) {
  if (name === undefined) return undefined;
  const treesDir = path.join(websiteDir, 'generated', 'versions');
  const extracted = fs.existsSync(treesDir) ? fs.readdirSync(treesDir) : [];
  const tag = extracted.find((entry) => entry === `v${name}`);
  if (!tag) throw new Error('sync-docs: --version must name a release that sync-versions.mjs has extracted.');
  return tag;
}

const releaseTag = findReleaseTag(options.version);
const version = releaseTag?.slice(1);
// The files the documents come from: the working tree, or the extracted files of a release tag.
const repoDir = releaseTag ? path.join(websiteDir, 'generated', 'versions', releaseTag) : gitDir;
const docsDir = path.join(repoDir, 'docs');
const githubRef = releaseTag ?? 'main';

const SOURCE_LANG = 'en';
const GITHUB_BLOB = `https://github.com/polhem-dev/polhem/blob/${githubRef}/`;
const GITHUB_TREE = `https://github.com/polhem-dev/polhem/tree/${githubRef}/`;
const CHANGELOG_DIR = 'changelogs';
const UNLISTED_LABEL = 'More';
const TUTORIALS_DIR = 'tutorials';

// The output folder of each language. Other locales follow the layout Docusaurus expects for translated docs.
// Each folder's translated sidebar labels go to the JSON file of the same name next to it.
const versionFolder = version ? `version-${version}` : 'current';
const targets = {
  en: version ? path.join(websiteDir, 'versioned_docs', versionFolder) : path.join(websiteDir, 'generated', 'docs'),
  'zh-TW': path.join(websiteDir, 'i18n', 'zh-TW', 'docusaurus-plugin-content-docs', versionFolder),
};
const sidebarsFile = version
  ? path.join(websiteDir, 'versioned_sidebars', `${versionFolder}-sidebars.json`)
  : path.join(websiteDir, 'generated', 'sidebars.json');

const toPosix = (p) => p.split(path.sep).join('/');

function listFiles(dir, base = dir) {
  const out = [];
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) out.push(...listFiles(full, base));
    else out.push(toPosix(path.relative(base, full)));
  }
  return out;
}

// A language link is one whose target is ../<language code>/..., the same test check-docs-i18n.sh applies.
const LANG_LINK = /^\[[^\]]*\]\((?:\.\.\/)+[a-z][a-z](?:-[A-Za-z]+)?\/[^)]*\)/;
const SWITCH_SEPARATOR = ' · ';

function removeLanguageLinks(lines) {
  const title = lines.findIndex((l) => l.startsWith('# '));
  if (title < 0) return lines;
  const sw = lines.findIndex((l, i) => i > title && l.trim() !== '');
  if (sw < 0) return lines;
  let rest = lines[sw];
  let removed = false;
  for (let m = rest.match(LANG_LINK); m; m = rest.match(LANG_LINK)) {
    removed = true;
    rest = rest.slice(m[0].length);
    if (!rest.startsWith(SWITCH_SEPARATOR)) break;
    rest = rest.slice(SWITCH_SEPARATOR.length);
  }
  if (!removed) return lines;
  const out = [...lines];
  if (rest.trim() === '') {
    out.splice(sw, out[sw + 1] === '' ? 2 : 1);
  } else {
    out[sw] = rest;
  }
  return out;
}

// Rewrites a relative link target that leaves docs/<lang>/ to its GitHub URL. Targets inside stay as they are, and
// Docusaurus resolves them (a missing one fails the build).
function rewriteTarget(target, fileRel, lang) {
  if (/^([a-z][a-z0-9+.-]*:|#|\/)/i.test(target)) return target;
  const hashAt = target.indexOf('#');
  const pathPart = hashAt >= 0 ? target.slice(0, hashAt) : target;
  const hash = hashAt >= 0 ? target.slice(hashAt) : '';
  if (pathPart === '') return target;
  const langRoot = path.join(docsDir, lang);
  const resolved = path.resolve(path.dirname(path.join(langRoot, fileRel)), decodeURI(pathPart));
  const insideLang = toPosix(path.relative(langRoot, resolved));
  const isDir = fs.existsSync(resolved) && fs.statSync(resolved).isDirectory();
  const leaves = insideLang.startsWith('../') || path.isAbsolute(insideLang);
  // A folder inside docs/ is a page on the site only when it has a README.md; otherwise it is shown on GitHub.
  if (!leaves && !isDir) return target;
  if (!leaves && fs.existsSync(path.join(resolved, 'README.md'))) {
    return `${pathPart.replace(/\/?$/, '/')}README.md${hash}`;
  }
  const repoRel = toPosix(path.relative(repoDir, resolved));
  return (isDir ? GITHUB_TREE : GITHUB_BLOB) + encodeURI(repoRel) + hash;
}

const INLINE_LINK = /(!?\[(?:[^\]\\]|\\.)*\]\()(<[^>]*>|[^)\s]+)((?:\s+"[^"]*")?\))/g;
const REFERENCE_DEF = /^(\s{0,3}\[[^\]]+\]:\s*)(<[^>]*>|\S+)(.*)$/;

function rewriteLinks(lines, fileRel, lang) {
  let fence = null;
  return lines.map((line) => {
    const fenceMatch = line.match(/^\s*(`{3,}|~{3,})/);
    if (fenceMatch) {
      if (fence === null) fence = fenceMatch[1];
      else if (fenceMatch[1].startsWith(fence[0]) && fenceMatch[1].length >= fence.length) fence = null;
      return line;
    }
    if (fence !== null) return line;
    const fix = (t) => {
      const bare = t.startsWith('<') ? t.slice(1, -1) : t;
      const out = rewriteTarget(bare, fileRel, lang);
      return out === bare ? t : out;
    };
    const def = line.match(REFERENCE_DEF);
    if (def) return def[1] + fix(def[2]) + def[3];
    return line.replace(INLINE_LINK, (_, open, target, close) => open + fix(target) + close);
  });
}

// The date of the last commit that touched each file under docs/, keyed by its path relative to the repository.
// The copies are not tracked by git, so Docusaurus cannot find these dates itself; they are passed in front matter.
// A shallow clone only knows its own commits, so a build that shows the dates needs the full history.
function readLastUpdates() {
  const dates = new Map();
  let output = '';
  try {
    const range = releaseTag ? [releaseTag] : [];
    output = execFileSync('git', ['log', '--format=@%cs', '--name-only', ...range, '--', 'docs'], {
      cwd: gitDir,
      encoding: 'utf8',
      maxBuffer: 64 * 1024 * 1024,
    });
  } catch (error) {
    console.warn(`sync-docs: no git history, so pages show no last-updated date (${error.message.split('\n')[0]}).`);
    return dates;
  }
  let date = null;
  for (const line of output.split('\n')) {
    if (line.startsWith('@')) date = line.slice(1);
    else if (line !== '' && date && !dates.has(line)) dates.set(line, date);
  }
  return dates;
}

const lastUpdates = readLastUpdates();

const isTutorialChapter = (rel) => rel.startsWith(`${TUTORIALS_DIR}/`) && path.basename(rel) !== 'README.md';

const escapeHtml = (s) => s.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');

// Inline Markdown of a tutorial label: code spans and links, whose targets must leave docs/ (the complete code).
function labelHtml(text, fileRel, lang) {
  const code = (s) => escapeHtml(s).replace(/`([^`]+)`/g, '<code>$1</code>');
  let html = '';
  let rest = text;
  for (let m = rest.match(/\[([^\]]+)\]\(([^)\s]+)\)/); m; m = rest.match(/\[([^\]]+)\]\(([^)\s]+)\)/)) {
    const href = rewriteTarget(m[2], fileRel, lang);
    if (!href.startsWith('https:')) {
      throw new Error(`docs/${lang}/${fileRel}: the link in the chapter's time and code line must leave docs/ (${m[2]}).`);
    }
    html += code(rest.slice(0, m.index)) + `<a href="${escapeHtml(href)}">${code(m[1])}</a>`;
    rest = rest.slice(m.index + m[0].length);
  }
  return html + code(rest);
}

function renderTutorialMeta(lines, fileRel, lang) {
  const title = lines.findIndex((l) => l.startsWith('# '));
  const meta = lines.findIndex((l, i) => i > title && l.trim() !== '');
  if (title < 0 || meta < 0 || !lines[meta].includes(SWITCH_SEPARATOR)) {
    throw new Error(
      `docs/${lang}/${fileRel}: a tutorial chapter needs its time and complete code under the title, as parts separated by "${SWITCH_SEPARATOR}".`,
    );
  }
  const parts = lines[meta].split(SWITCH_SEPARATOR).map((part) => `<span>${labelHtml(part.trim(), fileRel, lang)}</span>`);
  const out = [...lines];
  // One part a line: the page lays them out as labels, and the markdown copy for language models, which drops the
  // tags, keeps them apart.
  out[meta] = `<p class="tutorial-meta">\n${parts.join('\n')}\n</p>`;
  return out;
}

function adaptDocument(text, fileRel, lang) {
  let lines = text.split('\n');
  if (lang !== SOURCE_LANG && /^<!-- source: .* -->$/.test(lines[0])) lines = lines.slice(1);
  lines = removeLanguageLinks(lines);
  lines = expandSnippets(lines, path.join(docsDir, lang, fileRel), repoDir);
  if (isTutorialChapter(fileRel)) lines = renderTutorialMeta(lines, fileRel, lang);
  lines = rewriteLinks(lines, fileRel, lang);
  const date = lastUpdates.get(`docs/${lang}/${fileRel}`);
  if (date) lines.unshift('---', 'last_update:', `  date: ${date}`, '---', '');
  return withDescription(lines.join('\n'));
}

function syncLanguage(lang) {
  const from = path.join(docsDir, lang);
  const to = targets[lang];
  fs.rmSync(to, { recursive: true, force: true });
  for (const rel of listFiles(from)) {
    const dest = path.join(to, rel);
    fs.mkdirSync(path.dirname(dest), { recursive: true });
    if (rel.endsWith('.md')) {
      fs.writeFileSync(dest, adaptDocument(fs.readFileSync(path.join(from, rel), 'utf8'), rel, lang));
    } else {
      fs.copyFileSync(path.join(from, rel), dest);
    }
  }
}

// Reads the numbered sections ("## 1. Start Here") of a docs index and the first link of each table row in them.
function readIndexSections(lang) {
  const lines = fs.readFileSync(path.join(docsDir, lang, 'README.md'), 'utf8').split('\n');
  const sections = [];
  let current = null;
  for (const line of lines) {
    const heading = line.match(/^## (\d+)\.\s+(.+)$/);
    if (heading) {
      current = { label: heading[2].trim(), links: [] };
      sections.push(current);
      continue;
    }
    if (line.startsWith('## ')) {
      current = null;
      continue;
    }
    if (current && line.startsWith('|')) {
      const link = line.match(/\[([^\]]+)\]\(([^)\s#]+)(?:#[^)]*)?\)/);
      if (link) current.links.push({ label: link[1], target: link[2] });
    }
  }
  return sections;
}

const docId = (rel) => rel.replace(/\.md$/, '');

function versionKey(name) {
  return name.replace(/\.md$/, '').split('.').map((n) => n.padStart(6, '0')).join('.');
}

const isTutorial = (rel) => rel.startsWith(`${TUTORIALS_DIR}/`);

// The tutorial sidebar: one category named by the first link of the section that lists the tutorials, opening the
// series' README.md, with the chapters under it labelled by their link texts.
function tutorialSidebar(section, enFiles) {
  const [series, ...chapters] = section.links.map((l) => ({ ...l, resolved: toPosix(path.normalize(l.target)) }));
  if (series.resolved !== `${TUTORIALS_DIR}/README.md`) {
    throw new Error(`docs/${SOURCE_LANG}/README.md: the tutorials section must start with ${TUTORIALS_DIR}/README.md.`);
  }
  const items = chapters.map((c) => {
    if (!isTutorial(c.resolved) || !enFiles.includes(c.resolved)) {
      throw new Error(`docs/${SOURCE_LANG}/README.md: ${c.target} in the tutorials section is not a tutorial document.`);
    }
    return { type: 'doc', id: docId(c.resolved), label: c.label };
  });
  return [{ type: 'category', label: series.label, collapsible: false, link: { type: 'doc', id: docId(series.resolved) }, items }];
}

function tutorialSectionIndex(sections) {
  return sections.findIndex((s) => s.links.some((l) => isTutorial(toPosix(path.normalize(l.target)))));
}

function buildSidebars() {
  const enFiles = listFiles(path.join(docsDir, SOURCE_LANG)).filter((f) => f.endsWith('.md'));
  const listed = new Set(['README.md']);
  const docs = [{ type: 'doc', id: 'README' }];
  const sections = readIndexSections(SOURCE_LANG);
  const tutorialAt = tutorialSectionIndex(sections);
  let tutorials = [];

  sections.forEach((section, index) => {
    if (index === tutorialAt) {
      tutorials = tutorialSidebar(section, enFiles);
      for (const l of section.links) listed.add(toPosix(path.normalize(l.target)));
      return;
    }
    const items = [];
    for (const { label, target } of section.links) {
      const resolved = toPosix(path.normalize(target));
      if (resolved.startsWith('../')) {
        items.push({ type: 'link', label, href: rewriteTarget(target, 'README.md', SOURCE_LANG) });
      } else if (isTutorial(resolved)) {
        throw new Error(`docs/${SOURCE_LANG}/README.md: ${target} is a tutorial, listed outside the tutorials section.`);
      } else if (enFiles.includes(resolved) && !listed.has(resolved)) {
        listed.add(resolved);
        items.push({ type: 'doc', id: docId(resolved) });
      }
    }
    docs.push({ type: 'category', label: section.label, collapsed: false, items });
  });

  const unlisted = enFiles.filter((f) => !listed.has(f) && !f.startsWith(`${CHANGELOG_DIR}/`));
  if (unlisted.length > 0) {
    console.warn(`sync-docs: not listed in docs/${SOURCE_LANG}/README.md, placed under "${UNLISTED_LABEL}":`);
    for (const f of unlisted) console.warn(`  ${f}`);
    docs.push({ type: 'category', label: UNLISTED_LABEL, items: unlisted.map((f) => ({ type: 'doc', id: docId(f) })) });
  }

  const changelog = enFiles
    .filter((f) => f.startsWith(`${CHANGELOG_DIR}/`))
    .sort((a, b) => versionKey(path.basename(b)).localeCompare(versionKey(path.basename(a))))
    .map((f) => ({ type: 'doc', id: docId(f), label: path.basename(f, '.md') }));

  // A version without tutorials (the releases before the tutorials were written) gets no tutorials sidebar.
  const sidebars = tutorials.length > 0 ? { tutorials, docs, changelog } : { docs, changelog };
  fs.mkdirSync(path.dirname(sidebarsFile), { recursive: true });
  fs.writeFileSync(sidebarsFile, JSON.stringify(sidebars, null, 2));
}

// Category labels of a translated sidebar, taken from that language's own README sections by position.
function writeSidebarTranslations(lang) {
  const source = readIndexSections(SOURCE_LANG);
  const translated = readIndexSections(lang);
  const messages = {};
  const tutorialAt = tutorialSectionIndex(source);
  source.forEach((section, i) => {
    if (!translated[i]) return;
    if (i !== tutorialAt) {
      messages[`sidebar.docs.category.${section.label}`] = { message: translated[i].label };
      return;
    }
    // The tutorial labels are link texts: the series, then each chapter, matched by position.
    const [series, ...chapters] = section.links;
    const [tSeries, ...tChapters] = translated[i].links;
    if (tSeries) messages[`sidebar.tutorials.category.${series.label}`] = { message: tSeries.label };
    chapters.forEach((c, j) => {
      if (tChapters[j]) messages[`sidebar.tutorials.doc.${c.label}`] = { message: tChapters[j].label };
    });
  });
  const out = `${targets[lang]}.json`;
  fs.writeFileSync(out, JSON.stringify(messages, null, 2));
}

for (const lang of Object.keys(targets)) syncLanguage(lang);
buildSidebars();
for (const lang of Object.keys(targets)) if (lang !== SOURCE_LANG) writeSidebarTranslations(lang);
console.log(version ? `sync-docs: copied docs/ of ${releaseTag} into version ${version}.` : 'sync-docs: copied docs/ into the site.');
