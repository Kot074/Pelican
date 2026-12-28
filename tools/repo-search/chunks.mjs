import { extname } from 'node:path';

export const maxChunkChars = 1400;
const maxChunkLines = 55;
const codeExtensions = new Set(['.cs', '.ts', '.tsx', '.js', '.jsx', '.mjs', '.cjs']);
const typeDeclaration = /^\s*(?:(?:export|default|public|private|internal|protected|partial|static|abstract|sealed|declare|readonly)\s+)*(?:class|interface|struct|record(?:\s+(?:class|struct))?|enum|namespace|type)\s+([\p{L}_$][\w$]*)/u;
const methodSignature = /^\s*(?:(?:export|default|public|private|protected|internal|static|readonly|abstract|override|async|virtual|sealed|partial|new|required|unsafe|function|[\w$.<>,?[\]]+)\s+)*([\p{L}_$][\w$]*)\s*(?:<[^(){};]+>\s*)?\(/u;
const variableDeclaration = /^\s*(?:(?:export|declare)\s+)*(?:const|let|var)\s+([\p{L}_$][\w$]*)\s*=/u;
const controlWords = new Set(['if', 'while', 'for', 'foreach', 'switch', 'catch', 'lock', 'using', 'return', 'await', 'throw', 'when']);

export function declaredName(line) {
  const name = typeDeclaration.exec(line)?.[1] ?? methodSignature.exec(line)?.[1]
    ?? variableDeclaration.exec(line)?.[1];
  return controlWords.has(name) ? undefined : name;
}

function codeMask(content) {
  // Retain offsets and line breaks while ignoring braces inside comments and strings.
  return content.replace(/\/\*[\s\S]*?(?:\*\/|$)|\/\/[^\n]*|"{3,}[\s\S]*?"{3,}|@"(?:""|[^"])*"|"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])*'|\x60(?:\\[\s\S]|[^\x60\\])*\x60/g,
    match => match.replace(/[^\n]/g, ' '));
}

function codeSections(lines) {
  const masked = codeMask(lines.join('\n')).split('\n');
  const sections = [];
  let depth = 0;
  let methodDepth;
  let pendingMethod = false;

  for (const [index, line] of masked.entries()) {
    const type = typeDeclaration.exec(line);
    const method = methodSignature.exec(line);
    const signature = method && !controlWords.has(method[1])
      ? masked.slice(index, index + 10).join('\n')
      : '';
    const methodBody = signature && /\)\s*(?::\s*[^;={}]+)?\s*(?:\{|=>)/.exec(signature);
    const declaration = type || (methodBody && methodDepth === undefined && !pendingMethod);
    if (declaration) {
      let start = index;
      while (start > 0 && /^\s*(?:\/\/\/|\[[^\]]+\]\s*$|@\w+)/.test(lines[start - 1])) start--;
      if (sections.at(-1)?.start !== start) sections.push({ start, label: declaration === type ? type[1] : method[1] });
      if (!type && methodBody[0].endsWith('{')) pendingMethod = true;
    }

    for (const brace of line.matchAll(/[{}]/g)) {
      if (brace[0] === '{') {
        if (pendingMethod) {
          methodDepth = depth;
          pendingMethod = false;
        }
        depth++;
      } else {
        depth = Math.max(0, depth - 1);
        if (methodDepth === depth) methodDepth = undefined;
      }
    }
  }
  return sections;
}

function markdownSections(lines) {
  let fence;
  const sections = [];
  for (const [start, line] of lines.entries()) {
    const marker = /^\s{0,3}(\x60{3,}|~{3,})(.*)$/.exec(line);
    if (marker) {
      if (!fence) fence = marker[1];
      else if (marker[1][0] === fence[0] && marker[1].length >= fence.length && !marker[2].trim()) fence = undefined;
      continue;
    }
    if (fence) continue;
    const heading = /^\s{0,3}#{1,6}\s+(.+?)\s*#*\s*$/.exec(line);
    if (heading) sections.push({ start, label: heading[1] });
    else if (start > 0 && /^\s{0,3}(?:=+|-+)\s*$/.test(line) && /\S/.test(lines[start - 1])
      && !/^\s*(?:[-#>|]|\d+\.)/.test(lines[start - 1])) {
      sections.push({ start: start - 1, label: lines[start - 1].trim() });
    }
  }
  return sections;
}

function* bounded(lines, from, to, label) {
  for (let start = from; start < to;) {
    if (lines[start].length > maxChunkChars) {
      const characters = Array.from(lines[start]);
      let offset = 0;
      while (offset < characters.length) {
        let end = offset;
        let length = 0;
        while (end < characters.length && length + characters[end].length <= maxChunkChars) {
          length += characters[end++].length;
        }
        const text = characters.slice(offset, end).join('').trimEnd();
        if (text.trim()) yield { start: start + 1, end: start + 1, text, label };
        offset = end;
      }
      start++;
      continue;
    }

    let end = start;
    let length = 0;
    let naturalBreak = start;
    while (end < to && end - start < maxChunkLines) {
      const nextLength = lines[end].length + Number(end > start);
      if (length + nextLength > maxChunkChars) break;
      length += nextLength;
      if (!lines[end].trim() || /^\s*}\s*[;,]?\s*$/.test(lines[end])) naturalBreak = end + 1;
      end++;
    }
    if (end < to && naturalBreak > start + (end - start) / 2) end = naturalBreak;
    const text = lines.slice(start, end).join('\n').trimEnd();
    if (text.trim()) yield { start: start + 1, end, text, label };
    start = end;
  }
}

export function* chunks(path, content) {
  const lines = content.split(/\r\n|\n|\r/);
  const extension = extname(path).toLowerCase();
  const sections = extension === '.md' ? markdownSections(lines)
    : codeExtensions.has(extension) ? codeSections(lines) : [];
  if (sections[0]?.start !== 0) sections.unshift({ start: 0, label: '' });
  for (const [index, section] of sections.entries()) {
    const end = sections[index + 1]?.start ?? lines.length;
    yield* bounded(lines, section.start, end, section.label);
  }
}
