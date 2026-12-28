import { DatabaseSync } from 'node:sqlite';
import { existsSync, mkdirSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseArgs } from 'node:util';
import { dimensions, dtype, indexIsCurrent, indexRows, indexVersion, model, repositorySources, revision, updateIndex } from './index.mjs';
import { searchResults } from './ranking.mjs';

const root = fileURLToPath(new URL('../../', import.meta.url));
const cache = join(root, '.search-cache');
const indexFile = join(cache, 'index.sqlite');

async function loadModel(download = false) {
  const { pipeline, env } = await import('@huggingface/transformers');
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
    const statistics = await updateIndex(db, repositorySources(root), async inputs => {
      extractor ??= await loadModel();
      return embeddings(extractor, inputs);
    }, indexed => console.error('Обновлено файлов: ' + indexed));
    return statistics;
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

async function ensureIndex() {
  if (existsSync(indexFile)) {
    const db = new DatabaseSync(indexFile, { readOnly: true });
    try {
      db.exec('PRAGMA busy_timeout = 5000; BEGIN');
      if (indexIsCurrent(db, repositorySources(root))) return;
    } finally {
      db.close();
    }
  }
  try {
    await update();
  } catch (error) {
    throw new Error('Не удалось обновить поисковый индекс: ' + error.message, { cause: error });
  }
}

async function search(query, limit, path) {
  await ensureIndex();
  const db = new DatabaseSync(indexFile, { readOnly: true });
  let extractor;
  try {
    db.exec('PRAGMA busy_timeout = 5000');
    if (db.prepare('SELECT version FROM metadata').get()?.version !== indexVersion) {
      throw new Error('Обновите индекс командой index.');
    }
    extractor = await loadModel();
    const [vector] = await embeddings(extractor, ['query: ' + query]);
    function* scoredRows() {
      for (const { vector: blob, ...row } of indexRows(db, path)) {
        yield { ...row, semantic: cosine(blob, vector) };
      }
    }
    console.log(JSON.stringify(searchResults(scoredRows(), query, limit), null, 2));
  } finally {
    db.close();
    await extractor?.dispose();
  }
}

async function main() {
  const { positionals, values } = parseArgs({
    allowPositionals: true,
    options: { limit: { type: 'string' }, path: { type: 'string', default: '' } },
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
      console.log(JSON.stringify(await update()));
      break;
    case 'ensure':
      await ensureIndex();
      break;
    case 'search': {
      const query = words.join(' ').trim();
      const limit = values.limit === undefined ? undefined : Number(values.limit);
      const rawPath = values.path.replaceAll('\\', '/');
      const path = rawPath.replace(/^\.\//, '').replace(/\/+$/, '');
      if (!query || (limit !== undefined && (!Number.isInteger(limit) || limit < 1 || limit > 20))) {
        throw new Error('Укажите запрос и --limit от 1 до 20.');
      }
      if (rawPath.startsWith('/') || /(^|\/)\.\.?(\/|$)|:/.test(path)) {
        throw new Error('Укажите относительный путь внутри репозитория.');
      }
      await search(query, limit, path);
      break;
    }
    default:
      throw new Error('Команды: setup, index, ensure, search "запрос" [--limit 1-20] [--path папка].');
  }
}

main().catch(error => {
  console.error(error.message);
  process.exitCode = 1;
});
