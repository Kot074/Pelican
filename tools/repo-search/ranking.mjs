import { basename, extname } from 'node:path';
import { declaredName } from './chunks.mjs';

const candidateLimit = 96;
const rankConstant = 24;
const defaultCount = 3;
const maxAdaptiveCount = 7;
const contextBudget = 6000;
const stopWords = new Set(
  'the a an how where what which is are for in of to and or by with open spec openspec requirements requirement implemented implementation code где как что какой какая какие для по из при это или о об на в и с к требования требование реализация реализована реализован реализовано код'.split(' '),
);

function tokens(value) {
  return value
    .replace(/(\p{Ll}|\p{N})(\p{Lu})/gu, '$1 $2')
    .replace(/(\p{Lu})(\p{Lu}\p{Ll})/gu, '$1 $2')
    .toLowerCase().match(/[\p{L}\p{N}]+/gu) ?? [];
}

function foldTerm(term) {
  return /^[а-яё]{5,}$/u.test(term)
    ? term.replace(/^([а-яё]{4,}?)(?:иями|ями|ами|ого|ему|ыми|ими|ов|ам|ям|ом|ых|ые|ие|ию|ия|ии|ей|ах|ях|а|я|у|ю|ы|и|е)$/u, '$1')
    : term;
}

function termSet(text) {
  return new Set(tokens(text).map(foldTerm));
}

function escapeRegex(value) {
  return value.replace(/[.*+?^\x24{}()|[\]\\]/g, '\\$&');
}

function queryDetails(query) {
  const lower = query.toLowerCase();
  const intent = /(?:\b(?:openspec|requirements?|specification)\b|требовани|спецификаци)/iu.test(lower) ? 'spec'
    : /(?:\b(?:implementation|implemented|source code|defined|handler)\b|реализ|исходник|обработчик|определ[её]н)/iu.test(lower) ? 'code' : '';
  const terms = [...new Set(tokens(query).filter(term => term.length >= 2 && !stopWords.has(term)).map(foldTerm))];
  const exact = query.match(/\x60([^\x60]+)\x60/g)?.map(value => value.slice(1, -1)) ?? [];
  exact.push(...(query.replaceAll('\\', '/').match(/\/?[\w.$-]+(?:\/[\w\x24{}.$-]+)+|[\w$-]+\.[A-Za-z0-9]+/g) ?? []));
  for (const identifier of query.match(/\b[A-Za-z_][\w$]*\b/g) ?? []) {
    if (/[a-z\d][A-Z]|[A-Z]{2,}[a-z]|_/.test(identifier) && !stopWords.has(identifier.toLowerCase())) {
      exact.push(identifier);
    }
  }
  if (/^[A-Za-z_$][\w$]{2,}$/.test(query) && !stopWords.has(lower)) exact.push(query);
  const anchors = [...new Set(exact.map(value => value.replaceAll('\\', '/').toLowerCase()))]
    .slice(0, 12).map(value => ({
      value,
      pattern: new RegExp(
        '(?<![\\p{L}\\p{N}_$' + (value.includes('/') ? '/.-' : '') + '])'
        + escapeRegex(value)
        + '(?![\\p{L}\\p{N}_$' + (value.includes('/') ? '/.-' : '') + '])', 'u',
      ),
    }));
  return { intent, terms, anchors };
}

function sourceKind(path) {
  if (path.startsWith('openspec/specs/')) return 'spec';
  if (/(?:^|\/)(?:[^/]+\.)?tests?(?:\/|[.])/i.test(path) || /\.(?:spec|test)\.[^.]+$/i.test(path)) return 'test';
  if (/\.(?:cs|[cm]?js|jsx|tsx?)$/i.test(path)) return 'code';
  if (/\.(?:md|txt)$/i.test(path)) return 'docs';
  return 'config';
}

function lexicalMatch(row, query, kind) {
  const path = row.path.toLowerCase();
  const file = basename(path);
  const stem = basename(path, extname(path));
  const lower = row.text.toLowerCase();
  const matchedAnchors = new Set();
  let anchorScore = 0;
  let strength = 0;
  let matchIndex = -1;
  for (const { value, pattern } of query.anchors) {
    const fileHit = path === value || path.endsWith('/' + value) || file === value || stem === value;
    const match = pattern.exec(lower);
    if (!fileHit && !match) continue;
    matchedAnchors.add(value);
    const definition = match && (kind === 'code' || kind === 'test') && !value.includes('/') && !value.includes('.')
      && (row.label.toLowerCase() === value || row.text.split('\n')
        .some(line => declaredName(line)?.toLowerCase() === value));
    const fileEntry = fileHit && row.start === 1 && (value.includes('.') || value.includes('/'));
    const route = match && value.includes('/');
    strength = Math.max(strength, definition || fileEntry ? 3 : route ? 2 : 1);
    anchorScore += definition ? 42 : fileEntry ? 36 : route ? 32 : fileHit ? 18 : 13;
    if (matchIndex === -1 && match) matchIndex = match.index;
  }

  const coverage = new Set();
  let termScore = 0;
  if (query.terms.length) {
    const pathTerms = termSet(row.path);
    const labelTerms = termSet(row.label);
    const bodyTerms = termSet(row.text);
    for (const term of query.terms) {
      const inPath = pathTerms.has(term);
      const inLabel = labelTerms.has(term);
      const inBody = bodyTerms.has(term);
      if (inPath || inLabel || inBody) {
        coverage.add(term);
        termScore += (inPath ? 2 : 0) + (inLabel ? 2 : 0) + (inBody ? 1 : 0);
      }
    }
  }

  return { lexical: anchorScore + termScore + coverage.size ** 2, strength, coverage, matchedAnchors, matchIndex };
}

function compareLocation(left, right) {
  return (left.path < right.path ? -1 : left.path > right.path ? 1 : 0)
    || left.start - right.start || left.end - right.end;
}

function ranks(rows, key) {
  return new Map(rows.filter(row => key === 'semantic' || row[key] > 0)
    .sort((left, right) => right[key] - left[key] || right.semantic - left.semantic || compareLocation(left, right))
    .slice(0, candidateLimit).map((row, index) => [row, index + 1]));
}

function specificationReferenceRanks(semantic, rows, bestSimilarity) {
  const relevantSpecs = [...semantic.keys()].filter(row =>
    row.kind === 'spec' && row.semantic >= bestSimilarity - 0.035).slice(0, 6);
  const names = new Set(relevantSpecs.flatMap(row =>
    [...row.text.matchAll(/\x60([A-Za-z][A-Za-z0-9_]{3,})\x60/g)].map(match => match[1]))
    .filter(name => /[a-z][A-Z]|_/.test(name)));
  const references = [...names].slice(0, 8).map(name =>
    new RegExp('(?<![\\w$])' + escapeRegex(name) + '(?=[A-Z_]|[^\\w$]|$)'));

  if (!references.length) return new Map();
  for (const row of rows) {
    if (row.kind !== 'code' || row.semantic < bestSimilarity - 0.07) continue;
    row.references = references.filter(reference => reference.test(row.text)).length;
  }
  return ranks(rows, 'references');
}

function adaptiveResults(rows, query) {
  const chosen = [];
  const terms = new Set();
  const anchors = new Set();
  const paths = new Set();
  let remaining = contextBudget;
  for (const row of rows) {
    if (chosen.length >= maxAdaptiveCount || remaining <= 0) break;
    if (row.text.length > remaining || overlaps(chosen, row)) continue;
    if (chosen.length >= defaultCount) {
      if (query.anchors.length && query.anchors.every(({ value }) => anchors.has(value))) break;
      if (!query.anchors.length && query.terms.length && terms.size / query.terms.length >= 0.75) break;
      if (row.score < chosen[0].score * 0.48) break;
      const addsTerm = [...row.coverage].some(term => !terms.has(term));
      const addsAnchor = [...row.matchedAnchors].some(anchor => !anchors.has(anchor));
      const addsSemanticSource = !query.anchors.length && !paths.has(row.path)
        && row.semantic >= chosen[0].semantic - 0.035;
      if (!addsTerm && !addsAnchor && !addsSemanticSource) continue;
    }
    chosen.push(row);
    remaining -= row.text.length;
    paths.add(row.path);
    for (const term of row.coverage) terms.add(term);
    for (const anchor of row.matchedAnchors) anchors.add(anchor);
  }
  return chosen;
}

function overlaps(chosen, row) {
  return chosen.some(other => other.path === row.path && row.start <= other.end && other.start <= row.end);
}

export function searchResults(input, text, limit) {
  const query = queryDetails(text);
  const rows = Array.from(input, row => {
    const kind = sourceKind(row.path);
    return { ...row, ...lexicalMatch(row, query, kind), kind };
  });
  const semantic = ranks(rows, 'semantic');
  const bestSimilarity = semantic.keys().next().value?.semantic ?? Infinity;
  const references = query.intent === 'code' && !query.anchors.length
    ? specificationReferenceRanks(semantic, rows, bestSimilarity) : new Map();
  const lexical = ranks(rows, 'lexical');
  // Give the preferred source its own candidate pool when its similarity is competitive.
  const preferred = query.intent ? ranks(rows.filter(row =>
    row.kind === query.intent && row.semantic >= bestSimilarity - 0.06), 'semantic') : new Map();
  const candidates = [...new Set([...semantic.keys(), ...lexical.keys(), ...preferred.keys(), ...references.keys()])];
  const lexicalWeight = query.anchors.length ? 1.05 : 0.72;

  for (const row of candidates) {
    const semanticRank = semantic.get(row) ?? Infinity;
    const lexicalRank = lexical.get(row) ?? Infinity;
    const preferredRank = preferred.get(row) ?? Infinity;
    const referenceRank = references.get(row) ?? Infinity;
    row.score = 1 / (rankConstant + semanticRank) + lexicalWeight / (rankConstant + lexicalRank)
      + 0.9 / (rankConstant + preferredRank) + 1.6 / (rankConstant + referenceRank)
      + (row.strength === 3 ? 0.056 : row.strength === 2 ? 0.032 : row.strength === 1 ? 0.010 : 0);
  }
  candidates.sort((left, right) => right.score - left.score || compareLocation(left, right));
  const selected = limit === undefined ? adaptiveResults(candidates, query) : [];
  if (limit !== undefined) {
    for (const row of candidates) {
      if (!overlaps(selected, row)) selected.push(row);
      if (selected.length >= limit) break;
    }
  }
  return selected.map(row => {
    const offset = Math.max(0, Math.min(row.matchIndex - 70, row.text.length - 320));
    return {
      path: row.path, start: row.start, end: row.end,
      score: Number(row.score.toFixed(5)),
      preview: row.text.slice(offset, offset + 320),
    };
  });
}
