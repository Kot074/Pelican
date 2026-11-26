import { pipeline, env } from '@huggingface/transformers';
import { DatabaseSync } from 'node:sqlite';
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, lstatSync, mkdirSync, readFileSync, realpathSync } from 'node:fs';
import { basename, extname, isAbsolute, join, relative, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';

const root = fileURLToPath(new URL('../../', import.meta.url));
const cache = join(root, '.search-cache');
const indexFile = join(cache, 'index.sqlite');
const model = 'Xenova/multilingual-e5-small';
const revision = '761b726dd34fb83930e26aab4e9ac3899aa1fa78';
const dtype = 'q8';
const dimensions = 384;
const indexVersion = JSON.stringify([1, model, revision, dtype, dimensions]);
const maxFileBytes = 512 * 1024;
const maxChunkChars = 900;
const extensions = new Set(
  '.cs .csproj .sln .slnx .props .targets .ts .tsx .js .jsx .mjs .cjs .html .css .scss .md .txt .json .yaml .yml .conf .sql .sh .ps1 .http .toml .xml .version'.split(' '),
);
const filenames = new Set(['.gitignore', '.dockerignore', '.editorconfig', '.prettierrc']);
const decoder = new TextDecoder('utf-8', { fatal: true });

function eligible(path) {
  const lower = path.toLowerCase();
  const name = basename(lower);
  return !lower.startsWith('openspec/changes/archive/')
    && !/(^|\/)(node_modules|bin|obj|dist|coverage|\.angular|\.search-cache|\.git|\.codex|\.agents|\.aws)(\/|$)/.test(lower)
    && !/(^|[._-])(secrets?|credentials?|passwords?|tokens?)([._-]|$)/.test(name)
    && !name.startsWith('.env')
    && !/^appsettings(?:\..+)?\.json$/.test(name)
    && name !== 'package-lock.json'
    && (extensions.has(extname(name)) || filenames.has(name) || /^dockerfile(?:\.|$)/.test(name));
}

function* repositorySources() {
  const canonicalRoot = realpathSync(root);
  const listing = execFileSync('git', ['ls-files', '-z', '--cached', '--others', '--exclude-standard'], {
    cwd: root, encoding: 'utf8', maxBuffer: 16 * 1024 * 1024,
  });
  for (const path of new Set(listing.split('\0').filter(eligible))) {
    const absolute = join(root, path);
    let source;
    try {
      const stat = lstatSync(absolute);
      if (!stat.isFile() || stat.size > maxFileBytes) continue;
      const canonicalPath = realpathSync(absolute);
      const relativePath = relative(canonicalRoot, canonicalPath);
      if (isAbsolute(relativePath) || relativePath === '..' || relativePath.startsWith('..' + sep)) continue;
      source = readFileSync(canonicalPath);
    } catch (error) {
      if (error.code === 'ENOENT' || error.code === 'ENOTDIR') continue;
      throw error;
    }
    if (source.includes(0) || source.length > maxFileBytes) continue;
    let content;
    try {
      content = decoder.decode(source);
    } catch (error) {
      if (error.code === 'ERR_ENCODING_INVALID_ENCODED_DATA') continue;
      throw error;
    }
    yield { path, content, hash: createHash('sha256').update(source).digest('hex') };
  }
}

function* chunks(content) {
  const lines = content.split(/\r\n|\n|\r/);
  for (let start = 0; start < lines.length;) {
    let end = start;
    let length = 0;
    while (end < lines.length && end - start < 32) {
      const nextLength = Math.min(lines[end].length, maxChunkChars) + 1;
      if (end > start && length + nextLength > maxChunkChars) break;
      length += nextLength;
      end += 1;
    }
    const text = lines.slice(start, end).join('\n').slice(0, maxChunkChars).trimEnd();
    if (text.trim()) yield { start: start + 1, end, text };
    if (end === lines.length) break;
    start = Math.max(start + 1, end - (end - start > 8 ? 4 : 0));
  }
}

async function loadModel(download = false) {
  env.cacheDir = join(cache, 'models');
  env.allowLocalModels = !download;
  env.localModelPath = env.cacheDir;
  env.allowRemoteModels = download;
  if (!download && !existsSync(join(env.cacheDir, model, revision, 'onnx', 'model_quantized.onnx'))) {
    throw new Error('Локальная модель отсутствует. Выполните команду setup.');
  }
  return pipeline('feature-extraction', download ? model : model + '/' + revision, {
    ...(download ? { revision } : {}), dtype, device: 'cpu',
  });
}

async function embeddings(extractor, inputs) {
  const tensor = await extractor(inputs, { pooling: 'mean', normalize: true });
  if (tensor.dims[0] !== inputs.length || tensor.dims[1] !== dimensions) {
    throw new Error('Неожиданный размер эмбеддинга.');
  }
  const rows = [];
  for (let index = 0; index < inputs.length; index += 1) {
    rows.push(tensor.data.subarray(index * dimensions, (index + 1) * dimensions));
  }
  return rows;
}

async function update() {
  mkdirSync(cache, { recursive: true });
  const db = new DatabaseSync(indexFile, { enableForeignKeyConstraints: true });
  let extractor;
  try {
    db.exec('PRAGMA busy_timeout = 5000; BEGIN IMMEDIATE');
    db.exec([
      'CREATE TABLE IF NOT EXISTS metadata (version TEXT NOT NULL)',
      'CREATE TABLE IF NOT EXISTS files (path TEXT PRIMARY KEY, hash TEXT NOT NULL)',
      'CREATE TABLE IF NOT EXISTS chunks (path TEXT REFERENCES files(path) ON DELETE CASCADE, start INTEGER, end INTEGER, text TEXT, vector BLOB, PRIMARY KEY (path, start))',
    ].join('; '));
    if (db.prepare('SELECT version FROM metadata').get()?.version !== indexVersion) {
      db.exec('DELETE FROM files; DELETE FROM metadata');
      db.prepare('INSERT INTO metadata VALUES (?)').run(indexVersion);
    }

    const existing = new Map(db.prepare('SELECT path, hash FROM files').all().map(row => [row.path, row.hash]));
    const remove = db.prepare('DELETE FROM files WHERE path = ?');
    const insertFile = db.prepare('INSERT INTO files VALUES (?, ?)');
    const insertChunk = db.prepare('INSERT INTO chunks VALUES (?, ?, ?, ?, ?)');
    let indexed = 0;
    let unchanged = 0;
    for (const source of repositorySources()) {
      const oldHash = existing.get(source.path);
      existing.delete(source.path);
      if (oldHash === source.hash) {
        unchanged += 1;
        continue;
      }
      remove.run(source.path);
      insertFile.run(source.path, source.hash);
      const fragments = Array.from(chunks(source.content));
      for (let offset = 0; offset < fragments.length; offset += 16) {
        extractor ??= await loadModel();
        const batch = fragments.slice(offset, offset + 16);
        const vectors = await embeddings(extractor, batch.map(chunk => 'passage: ' + source.path + '\n' + chunk.text));
        for (const [index, chunk] of batch.entries()) {
          const vector = vectors[index];
          insertChunk.run(source.path, chunk.start, chunk.end, chunk.text,
            new Uint8Array(vector.buffer, vector.byteOffset, vector.byteLength));
        }
      }
      indexed += 1;
      if (indexed % 50 === 0) console.error('Обновлено файлов: ' + indexed);
    }
    for (const path of existing.keys()) remove.run(path);
    const count = db.prepare('SELECT count(*) AS count FROM chunks').get().count;
    db.exec('COMMIT');
    console.log(JSON.stringify({ indexed, unchanged, removed: existing.size, chunks: count }));
  } finally {
    db.close();
    await extractor?.dispose();
  }
}

function cosine(blob, query) {
  const vector = new DataView(blob.buffer, blob.byteOffset, blob.byteLength);
  let score = 0;
  for (let index = 0; index < query.length; index += 1) {
    score += vector.getFloat32(index * 4, true) * query[index];
  }
  return score;
}

async function search(query, limit, path) {
  if (!existsSync(indexFile)) throw new Error('Локальный индекс отсутствует. Выполните команду index.');
  const db = new DatabaseSync(indexFile, { readOnly: true });
  let extractor;
  try {
    db.exec('PRAGMA busy_timeout = 5000');
    if (db.prepare('SELECT version FROM metadata').get()?.version !== indexVersion) {
      throw new Error('Обновите индекс командой index.');
    }
    extractor = await loadModel();
    const [vector] = await embeddings(extractor, ['query: ' + query]);
    const rows = db.prepare(
      "SELECT path, start, end, text, vector FROM chunks WHERE ? = '' OR path = ? OR substr(path, 1, length(?) + 1) = ? || '/'",
    ).iterate(path, path, path, path);
    const matches = [];
    for (const row of rows) {
      const score = cosine(row.vector, vector);
      const { path, start, end, text } = row;
      matches.push({ path, start, end, score, preview: text.slice(0, 320) });
    }
    matches.sort((left, right) => right.score - left.score);
    const results = [];
    for (const match of matches) {
      if (results.some(result => result.path === match.path && result.start <= match.end && match.start <= result.end)) continue;
      results.push(match);
      if (results.length === limit) break;
    }
    console.log(JSON.stringify(results.map(match => ({
      ...match, score: Number(match.score.toFixed(4)),
    })), null, 2));
  } finally {
    db.close();
    await extractor?.dispose();
  }
}

async function main() {
  const { positionals, values } = parseArgs({
    allowPositionals: true,
    options: { limit: { type: 'string', default: '5' }, path: { type: 'string', default: '' } },
  });
  const [command, ...words] = positionals;
  switch (command) {
    case 'setup': {
      const extractor = await loadModel(true);
      await extractor.dispose();
      console.log('Модель сохранена в .search-cache/models.');
      break;
    }
    case 'index':
      await update();
      break;
    case 'search': {
      const query = words.join(' ').trim();
      const limit = Number(values.limit);
      const rawPath = values.path.replaceAll('\\', '/');
      const path = rawPath.replace(/^\.\//, '').replace(/\/+$/, '');
      if (!query || !Number.isInteger(limit) || limit < 1 || limit > 20) {
        throw new Error('Укажите запрос и --limit от 1 до 20.');
      }
      if (rawPath.startsWith('/') || /(^|\/)\.\.?(\/|$)|:/.test(path)) {
        throw new Error('Укажите относительный путь внутри репозитория.');
      }
      await search(query, limit, path);
      break;
    }
    default:
      throw new Error('Команды: setup, index, search "запрос" [--limit 5] [--path папка].');
  }
}

main().catch(error => {
  console.error(error.message);
  process.exitCode = 1;
});
