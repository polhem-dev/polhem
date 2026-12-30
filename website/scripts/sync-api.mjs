// Generates the API reference from the XML documentation comments of the packages under src/, and writes its sidebar.
//
// A package is a project src/<Name>/<Name>.csproj that is not marked <IsPackable>false</IsPackable>. `docfx metadata`
// (pinned in .config/dotnet-tools.json) reads their sources and writes one markdown page per public type; it compiles
// the projects in memory, so nothing has to be built first. This script then turns its output into the pages of the
// site's `api` docs instance:
//   - The pages are grouped by package (website/generated/api/<Package>/), each package gets an index page listing its
//     namespaces and types with their summaries, and the root index page lists the packages with their descriptions.
//     docfx's own namespace pages are dropped; links to them go to the namespace's section of the package index.
//   - The HTML docfx leaves in descriptions (<see cref> as <xref>, <c>, <para>, <list>, <code>) becomes markdown. A
//     <see cref> to a type of another package links to its page, one to a .NET type to learn.microsoft.com. An HTML tag
//     this script does not convert fails the run, since the site parses the pages as CommonMark and would show it as
//     text.
//   - The anchors docfx puts in headings become heading ids, so links to a member keep working.
//   - The "Inherited Members" lists are removed: they repeat every member of every base type, mostly the BCL's, and
//     make up most of a page. The inheritance chain above them links to each base type.
//   - Each page gets a `description` front matter from its summary; see descriptions.mjs.
//   - The razor `_Imports` classes the Razor generator declares in each Blazor package are not part of the API and are
//     left out.
//
// The reference follows the checkout it is built from, which for the published site is main, while the site's documents are
// the latest release's. The index pages say so (UNRELEASED_NOTE).
//
// The reference is English only. The site builds the `api` docs instance in English alone, and the other locales
// link to the English pages (see docusaurus.config.js). Everything this script writes is ignored by git.

import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { withDescription } from './descriptions.mjs';

const websiteDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const repoDir = path.resolve(websiteDir, '..');
const srcDir = path.join(repoDir, 'src');
const workDir = path.join(websiteDir, 'generated', 'docfx');
const docfxOut = path.join(workDir, 'out');
const apiDir = path.join(websiteDir, 'generated', 'api');
const sidebarFile = path.join(websiteDir, 'generated', 'api-sidebars.json');

const LEARN = 'https://learn.microsoft.com/dotnet/api/';
const NUGET = 'https://www.nuget.org/packages/';
const GITHUB_TREE = 'https://github.com/polhem-dev/polhem/tree/main/';
const UNRELEASED_NOTE =
  'This reference is built from the main branch, so it can contain members that are not released yet.';
const KINDS = [
  ['Class', 'Classes'],
  ['Struct', 'Structs'],
  ['Interface', 'Interfaces'],
  ['Enum', 'Enums'],
  ['Delegate', 'Delegates'],
];

// The tags docfx or an XML comment can leave in a page. One that is still there after the conversion fails the run.
const HTML_TAGS = [
  'a', 'b', 'br', 'c', 'code', 'description', 'div', 'em', 'h1', 'h2', 'h3', 'h4', 'h5', 'h6', 'i', 'img', 'item', 'li',
  'list', 'ol', 'p', 'para', 'pre', 'see', 'seealso', 'span', 'strong', 'table', 'td', 'term', 'th', 'tr', 'ul', 'xref',
];
const HTML_TAG = new RegExp(String.raw`</?(?:${HTML_TAGS.join('|')})\b[^>]*>`);

// Marks the place of a block set aside while the text around it is converted. A private use character has no meaning in
// text; convertPages fails on a page that holds one.
const MARK = '\uE000';

const toPosix = (p) => p.split(path.sep).join('/');
const unescapeMd = (s) => s.replace(/\\(.)/g, '$1');
const idOf = (uid) => uid.replace(/[^A-Za-z0-9]/g, '_');
const decodeEntities = (s) =>
  s
    .replaceAll('&lt;', '<')
    .replaceAll('&gt;', '>')
    .replaceAll('&quot;', '"')
    .replaceAll('&#39;', "'")
    .replaceAll('&amp;', '&');

function inlineCode(text) {
  const code = decodeEntities(text);
  return code.includes('`') ? `\`\` ${code} \`\`` : `\`${code}\``;
}

function readPackages() {
  const packages = [];
  for (const name of fs.readdirSync(srcDir).sort()) {
    const csproj = path.join(srcDir, name, `${name}.csproj`);
    if (!fs.existsSync(csproj)) continue;
    const xml = fs.readFileSync(csproj, 'utf8');
    if (/<IsPackable>\s*false\s*<\/IsPackable>/i.test(xml)) continue;
    const description = xml.match(/<Description>([\s\S]*?)<\/Description>/);
    packages.push({ name, csproj, description: description ? decodeEntities(description[1].trim()) : '' });
  }
  return packages;
}

function runDocfx(packages) {
  fs.rmSync(workDir, { recursive: true, force: true });
  fs.mkdirSync(workDir, { recursive: true });
  const config = {
    metadata: [
      {
        src: [{ src: srcDir, files: packages.map((p) => toPosix(path.relative(srcDir, p.csproj))) }],
        dest: 'out',
        outputFormat: 'markdown',
      },
    ],
  };
  const configFile = path.join(workDir, 'docfx.json');
  fs.writeFileSync(configFile, JSON.stringify(config, null, 2));
  execFileSync('dotnet', ['tool', 'restore'], { cwd: repoDir, stdio: 'inherit' });
  execFileSync('dotnet', ['tool', 'run', 'docfx', 'metadata', configFile], { cwd: repoDir, stdio: 'inherit' });
}

// Ordinal order, the same on every machine.
const compareOrdinal = (a, b) => {
  if (a === b) return 0;
  return a < b ? -1 : 1;
};

// Reads docfx's pages: the type pages by file name, and which file holds each heading anchor.
function readDocfxPages(packages) {
  const packageNames = new Set(packages.map((p) => p.name));
  const types = new Map();
  const namespacePages = new Map();
  const anchors = new Map();
  for (const file of fs.readdirSync(docfxOut)) {
    if (!file.endsWith('.md')) continue;
    const base = file.slice(0, -3);
    const text = fs.readFileSync(path.join(docfxOut, file), 'utf8');
    const h1 = text.match(/^# <a id="([^"]+)"><\/a> (\w+) (.*)$/m);
    if (!h1) throw new Error(`docfx page without the expected title: ${file}`);
    const [, id, kind, title] = h1;
    if (kind === 'Namespace') {
      namespacePages.set(base, unescapeMd(title));
      continue;
    }
    if (base.endsWith('._Imports')) continue;
    const assembly = text.match(/^Assembly: (\S+)\.dll/m);
    const namespace = text.match(/^Namespace: \[((?:\\.|[^\]\\])+)\]/m);
    if (!assembly || !namespace) throw new Error(`docfx type page without its namespace or assembly: ${file}`);
    if (!packageNames.has(assembly[1])) continue;
    types.set(base, {
      base,
      id,
      kind,
      name: unescapeMd(title),
      pkg: assembly[1],
      namespace: unescapeMd(namespace[1]),
      text,
    });
    for (const m of text.matchAll(/<a id="([^"]+)"><\/a>/g)) anchors.set(m[1], base);
  }
  return { types, namespacePages, anchors };
}

function xrefText(uid, member) {
  const parts = uid
    .replace(/\(.*$/, '')
    .replace(/`+\d+/g, '')
    .split('.');
  return (member ? parts.slice(-2) : parts.slice(-1)).join('.');
}

// The packages that declare each namespace.
function groupNamespaces(types) {
  const namespacePackages = new Map();
  for (const t of types.values()) {
    if (!namespacePackages.has(t.namespace)) namespacePackages.set(t.namespace, []);
    const list = namespacePackages.get(t.namespace);
    if (!list.includes(t.pkg)) list.push(t.pkg);
  }
  return namespacePackages;
}

// The functions that turn docfx's links and <see cref> targets into links between the site's pages.
function createLinks({ types, namespacePages, anchors }) {
  const namespacePackages = groupNamespaces(types);

  // The title of a page has no anchor of its own on the site, so a link to the type itself drops docfx's anchor.
  const typeLink = (base, anchor) => {
    const t = types.get(base);
    const hash = anchor && anchor !== t.id ? `#${anchor}` : '';
    return `../${t.pkg}/${base}.md${hash}`;
  };
  const namespaceLink = (namespace, fromPkg) => {
    const pkgs = namespacePackages.get(namespace) ?? [];
    const pkg = pkgs.includes(fromPkg) ? fromPkg : pkgs[0];
    return pkg ? `../${pkg}/index.md#${idOf(namespace)}` : null;
  };

  // A <see cref> target: a type page, a member anchor, or (for a cref to an overload group) its first overload.
  function resolveUid(uid) {
    const base = uid.replaceAll('`', '-');
    if (types.has(base)) return { href: typeLink(base), member: false };
    const id = idOf(uid);
    if (anchors.has(id) && types.has(anchors.get(id))) return { href: typeLink(anchors.get(id), id), member: true };
    for (const [anchor, page] of anchors) {
      if (anchor.startsWith(`${id}_`) && types.has(page)) return { href: typeLink(page, anchor), member: true };
    }
    return null;
  }

  function convertXref(encodedUid, inner) {
    const uid = decodeURIComponent(decodeEntities(encodedUid));
    const target = resolveUid(uid);
    if (target) return `[${inner || xrefText(uid, target.member)}](${target.href})`;
    if (/^(System|Microsoft)\./.test(uid)) {
      const url = LEARN + uid.replace(/\(.*$/, '').replaceAll('`', '-').toLowerCase();
      return `[${inner || xrefText(uid, false)}](${url})`;
    }
    return inlineCode(inner || xrefText(uid, false));
  }

  function rewriteLink(whole, text, target, fromPkg) {
    const plain = unescapeMd(target);
    const m = plain.match(/^([^/#:]+)\.md(?:#(.*))?$/);
    if (!m) return whole;
    const [, base, anchor] = m;
    if (types.has(base)) return `[${text}](${typeLink(base, anchor)})`;
    if (namespacePages.has(base)) {
      const href = namespaceLink(namespacePages.get(base), fromPkg);
      if (href) return `[${text}](${href})`;
    }
    return text;
  }

  return { convertXref, rewriteLink };
}

// Turns the HTML lists of a page into markdown, indented by how deep each list is nested.
function convertLists(text) {
  const lists = [];
  return text.replace(/<(\/?)(ul|ol|li)>/g, (_, close, tag) => {
    if (tag !== 'li') {
      if (close) lists.pop();
      else lists.push(tag);
      return '\n\n';
    }
    if (close) return '';
    const indent = '   '.repeat(Math.max(0, lists.length - 1));
    return `\n${indent}${lists.at(-1) === 'ol' ? '1.' : '-'} `;
  });
}

function convertPage(t, { convertXref, rewriteLink }) {
  if (t.text.includes(MARK)) throw new Error(`The API page of ${t.base} holds U+E000, which sync-api uses as a mark.`);
  const blocks = [];
  const keep = (block) => `${MARK}${blocks.push(block) - 1}${MARK}`;
  let text = t.text.replace(/^```[\s\S]*?^```$/gm, keep);

  text = text.replace(/<pre><code(?: class="lang-(\w+)")?>([\s\S]*?)<\/code><\/pre>/g, (_, lang, code) => {
    const fence = ['```' + (lang ?? ''), decodeEntities(code), '```'].join('\n');
    return `\n\n${keep(fence)}\n\n`;
  });

  text = text.replace(/^#### Inherited Members\n[\s\S]*?(?=^#)/m, '');
  text = text.replace(/^# <a id="[^"]+"><\/a> ?(.*)$/m, '# $1');
  text = text.replace(/^(#{2,6}) <a id="([^"]+)"><\/a> ?(.*)$/gm, '$1 $3 {#$2}');
  text = text.replace(/\[((?:\\.|[^\]\\])*)\]\(((?:\\.|[^)\\\s])+)\)/g, (whole, linkText, target) =>
    rewriteLink(whole, linkText, target, t.pkg),
  );
  text = text.replace(/^Assembly: (\S+)[ \t]*$/m, `Package: [${t.pkg}](index.md)  \nAssembly: $1`);

  text = text.replace(/<xref href="([^"]+)"[^>]*>([\s\S]*?)<\/xref>/g, (_, uid, inner) => convertXref(uid, inner));
  text = text.replace(/<code(?: class="[^"]*")?>([\s\S]*?)<\/code>/g, (_, code) => keep(inlineCode(code)));
  text = text.replace(/<a href="([^"]+)">([\s\S]*?)<\/a>/g, '[$2]($1)');
  text = text.replace(/<\/?(?:b|strong)>/g, '**').replace(/<\/?(?:i|em)>/g, '*');
  text = text.replace(/<br\s*\/?>/g, '  \n');
  text = text.replace(/<\/?p>/g, '\n\n');
  text = convertLists(text);

  const leftover = text.match(HTML_TAG);
  if (leftover) throw new Error(`Unconverted HTML in the API page of ${t.base}: ${leftover[0]}`);

  text = text.replace(/[ \t]+\n\n/g, '\n\n').replace(/\n{3,}/g, '\n\n');
  for (let i = 0; /\uE000\d+\uE000/.test(text) && i < 3; i++) {
    text = text.replace(/\uE000(\d+)\uE000/g, (_, n) => blocks[Number(n)]);
  }
  return `${text.trim()}\n`;
}

// The summary of a type is the first paragraph under the namespace, package and assembly lines of its page.
function summaryOf(page) {
  const lines = page.split('\n');
  const start = lines.findIndex((l) => l.startsWith('Assembly: ')) + 1;
  const summary = [];
  for (let i = start; i < lines.length; i++) {
    const line = lines[i].trim();
    if (line === '' && summary.length === 0) continue;
    if (line === '' || line.startsWith('```') || line.startsWith('#')) break;
    summary.push(line);
  }
  return summary.join(' ');
}

function convertPages(pages) {
  const links = createLinks(pages);
  for (const t of pages.types.values()) {
    t.output = convertPage(t, links);
    t.summary = summaryOf(t.output);
  }
}

const byName = (a, b) => a.name.localeCompare(b.name, 'en');

// The lines of a package index that list the types of one namespace, by kind.
function namespaceLines(namespace, types) {
  const lines = [`## ${namespace} {#${idOf(namespace)}}`, ''];
  for (const [kind, plural] of KINDS) {
    const ofKind = types.filter((t) => t.kind === kind);
    if (ofKind.length === 0) continue;
    lines.push(`### ${plural}`, '');
    for (const t of ofKind) {
      const label = t.name.replace(/[[\]\\*_<>]/g, (c) => `\\${c}`);
      const summary = t.summary ? `: ${t.summary}` : '';
      lines.push(`- [${label}](${t.base}.md)${summary}`);
    }
    lines.push('');
  }
  return lines;
}

// Writes the index and the type pages of one package, and returns its sidebar categories, one a namespace.
function writePackage(pkg, pkgTypes) {
  const unknown = pkgTypes.filter((t) => !KINDS.some(([kind]) => kind === t.kind));
  if (unknown.length > 0) {
    const names = unknown.map((t) => `${t.kind} ${t.base}`).join(', ');
    throw new Error(`Unknown type kind: ${names}`);
  }

  const dir = path.join(apiDir, pkg.name);
  fs.mkdirSync(dir, { recursive: true });
  const lines = [
    `# ${pkg.name}`,
    '',
    pkg.description,
    '',
    `[NuGet](${NUGET}${pkg.name}) · [Source](${GITHUB_TREE}src/${pkg.name})`,
    '',
    UNRELEASED_NOTE,
    '',
  ];
  const categories = [];
  for (const namespace of [...new Set(pkgTypes.map((t) => t.namespace))].sort(compareOrdinal)) {
    const types = pkgTypes.filter((t) => t.namespace === namespace).sort(byName);
    lines.push(...namespaceLines(namespace, types));
    for (const t of types) fs.writeFileSync(path.join(dir, `${t.base}.md`), withDescription(t.output));
    const items = types.map((t) => ({ type: 'doc', id: `${pkg.name}/${t.base}`, label: t.name }));
    categories.push({ type: 'category', label: namespace, collapsed: true, items });
  }

  const index = lines.join('\n').trim();
  fs.writeFileSync(path.join(dir, 'index.md'), withDescription(`${index}\n`));
  return categories;
}

function writePages(packages, types) {
  fs.rmSync(apiDir, { recursive: true, force: true });
  fs.mkdirSync(apiDir, { recursive: true });
  const sidebar = [{ type: 'doc', id: 'index', label: 'Overview' }];
  const rootLines = [
    '# API reference',
    '',
    'The public types of each Polhem package, generated from their XML documentation comments. Each type has a page',
    'with its members; each package page lists its namespaces and types.',
    '',
    UNRELEASED_NOTE,
    '',
  ];

  for (const pkg of packages) {
    const pkgTypes = [...types.values()].filter((t) => t.pkg === pkg.name);
    if (pkgTypes.length === 0) continue;
    rootLines.push(`- [${pkg.name}](${pkg.name}/index.md): ${pkg.description}`);
    sidebar.push({
      type: 'category',
      label: pkg.name,
      collapsed: true,
      link: { type: 'doc', id: `${pkg.name}/index` },
      items: writePackage(pkg, pkgTypes),
    });
  }

  const root = rootLines.join('\n');
  fs.writeFileSync(path.join(apiDir, 'index.md'), withDescription(`${root}\n`));
  fs.writeFileSync(sidebarFile, `${JSON.stringify({ api: sidebar }, null, 2)}\n`);
}

const packages = readPackages();
runDocfx(packages);
const pages = readDocfxPages(packages);
convertPages(pages);
writePages(packages, pages.types);
console.log(`API reference: ${pages.types.size} types in ${packages.length} packages.`);
