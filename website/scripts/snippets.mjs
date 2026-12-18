// Replaces snippet links in a document with the code they point to, so the code a page shows is read from the real
// file at build time and never copied by hand.
//
// A snippet link is a line that holds nothing but a link whose title is "snippet":
//
//   [Program.cs](../../../samples/Tutorial/Step01/Program.cs#backend "snippet")
//
// The fragment names a region of the file; without one the whole file is shown. A region is the lines between a line
// that contains `#region <name>` and the next line that contains `#endregion`, so it can be marked in the comment
// syntax of any language: `#region backend` in C#, `<!-- #region fields -->` in XML, `@* #region page *@` in Razor,
// `#region call` in a shell script. Region markers are left out of what is shown, including those of regions nested
// inside the one shown. The link text becomes the title of the code block.
//
// On GitHub the line stays an ordinary link to the file. On the site a missing file, a missing region or a region
// that is not closed throws, which fails the build, so a snippet cannot silently drift from its source.

import fs from 'node:fs';
import path from 'node:path';

const SNIPPET_LINE = /^\s*\[([^\]]+)\]\(([^)\s]+)\s+"snippet"\)\s*$/;
const REGION_START = /#region\s+([\w.-]+)/;
const REGION_END = /#endregion\b/;

const LANGUAGES = {
  '.cs': 'csharp',
  '.csproj': 'xml',
  '.json': 'json',
  '.props': 'xml',
  '.razor': 'cshtml',
  '.sh': 'bash',
  '.xml': 'xml',
  '.yml': 'yaml',
};

function extractRegion(lines, region, where) {
  const start = lines.findIndex((l) => {
    const m = l.match(REGION_START);
    return m && m[1] === region;
  });
  if (start < 0) throw new Error(`${where}: region "${region}" not found.`);
  const again = lines.findIndex((l, i) => i > start && l.match(REGION_START)?.[1] === region);
  if (again >= 0) throw new Error(`${where}: region "${region}" is marked more than once.`);
  let depth = 0;
  for (let i = start + 1; i < lines.length; i++) {
    if (REGION_START.test(lines[i])) depth++;
    else if (REGION_END.test(lines[i])) {
      if (depth === 0) return lines.slice(start + 1, i);
      depth--;
    }
  }
  throw new Error(`${where}: region "${region}" has no #endregion.`);
}

// Leading tabs count as two spaces, the indentation of the XML definition files.
function dedent(lines) {
  const expanded = lines.map((l) => l.replace(/^\t+/, (tabs) => '  '.repeat(tabs.length)));
  const indents = expanded.filter((l) => l.trim() !== '').map((l) => l.match(/^ */)[0].length);
  const cut = indents.length > 0 ? Math.min(...indents) : 0;
  return expanded.map((l) => l.slice(cut).trimEnd());
}

function trimBlankEdges(lines) {
  let a = 0;
  let b = lines.length;
  while (a < b && lines[a].trim() === '') a++;
  while (b > a && lines[b - 1].trim() === '') b--;
  return lines.slice(a, b);
}

function codeBlock(title, language, code) {
  const longest = Math.max(2, ...(code.join('\n').match(/`+/g) ?? []).map((run) => run.length));
  const fence = '`'.repeat(longest + 1);
  return [`${fence}${language} title="${title}"`, ...code, fence];
}

/**
 * Expands the snippet links of one document.
 * @param {string[]} lines The lines of the document.
 * @param {string} documentPath The absolute path of the document, which relative links start from.
 * @param {string} repoDir The repository root; a snippet may not point outside it.
 * @returns {string[]} The lines with each snippet link replaced by a code block.
 */
export function expandSnippets(lines, documentPath, repoDir) {
  const out = [];
  let fence = null;
  lines.forEach((line, index) => {
    const fenceMatch = line.match(/^\s*(`{3,}|~{3,})/);
    if (fenceMatch) {
      if (fence === null) fence = fenceMatch[1];
      else if (fenceMatch[1].startsWith(fence[0]) && fenceMatch[1].length >= fence.length) fence = null;
    }
    const m = fence === null ? line.match(SNIPPET_LINE) : null;
    if (!m) {
      out.push(line);
      return;
    }
    const where = `${path.relative(repoDir, documentPath)}:${index + 1}`;
    const [, title, target] = m;
    const hashAt = target.indexOf('#');
    const filePart = decodeURI(hashAt >= 0 ? target.slice(0, hashAt) : target);
    const region = hashAt >= 0 ? target.slice(hashAt + 1) : null;
    const file = path.resolve(path.dirname(documentPath), filePart);
    if (path.relative(repoDir, file).startsWith('..')) throw new Error(`${where}: snippet ${target} leaves the repository.`);
    if (!fs.existsSync(file) || !fs.statSync(file).isFile()) throw new Error(`${where}: snippet file ${target} not found.`);

    const source = fs.readFileSync(file, 'utf8').replace(/\r\n/g, '\n').split('\n');
    const selected = region ? extractRegion(source, region, `${where}: ${filePart}`) : source;
    const code = trimBlankEdges(dedent(selected.filter((l) => !REGION_START.test(l) && !REGION_END.test(l))));
    if (code.length === 0) throw new Error(`${where}: snippet ${target} is empty.`);
    const language = LANGUAGES[path.extname(file).toLowerCase()] ?? 'text';
    out.push(...codeBlock(title, language, code));
  });
  return out;
}
