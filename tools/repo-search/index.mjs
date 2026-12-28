import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { lstatSync, readFileSync, realpathSync } from 'node:fs';
import { basename, extname, isAbsolute, join, relative, sep } from 'node:path';
import { chunks } from './chunks.mjs';

export const model = 'Xenova/multilingual-e5-small';
export const revision = '761b726dd34fb83930e26aab4e9ac3899aa1fa78';
export const dtype = 'q8';
export const dimensions = 384;
export const indexVersion = JSON.stringify([2, model, revision, dtype, dimensions]);

const maxFileBytes = 512 * 1024;
const extensions = new Set(
  '.cs .csproj .sln .slnx .props .targets .ts .tsx .js .jsx .mjs .cjs .html .css .scss .md .txt .json .yaml .yml .conf .sql .sh .ps1 .http .toml .xml .version'.split(' '),
);
const filenames = new Set(['.gitignore', '.dockerignore', '.editorconfig', '.prettierrc']);
const decoder = new TextDecoder('utf-8', { fatal: true });

function eligible(path) {
  const lower = path.toLowerCase();
  const name = basename(lower);
  return !lower.startsWith('openspec/changes/archive/')
    && !/(^|\/)(node_modules|bin|obj|dist|coverage|\.angular|\.search-cache|\.git|\.codex|\.codex-worktrees|\.agents|\.aws|\.gigacode|deploy-logs)(\/|$)/.test(lower)
    && !/(^|[._-])(secrets?|credentials?|passwords?|tokens?)([._-]|$)/.test(name)
    && !name.startsWith('.env')
    && !/^appsettings(?:\..+)?\.json$/.test(name)
    && !/^compose-(?:config|test-).*\.txt$/.test(name)
    && !/^(?:\.test-login\.ps1|[._]?test_login\.py|stub-users\.json|package-lock\.json)$/.test(name)
    && (extensions.has(extname(name)) || filenames.has(name) || /^dockerfile(?:\.|$)/.test(name));
}

export function* repositorySources(root) {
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

export async function updateIndex(db, sources, embed, progress = () => {}) {
  db.exec('PRAGMA busy_timeout = 5000; BEGIN IMMEDIATE');
  try {
    db.exec('CREATE TABLE IF NOT EXISTS metadata (version TEXT NOT NULL)');
    if (db.prepare('SELECT version FROM metadata').get()?.version !== indexVersion) {
      db.exec('DROP TABLE IF EXISTS chunks; DROP TABLE IF EXISTS files; DELETE FROM metadata');
      db.prepare('INSERT INTO metadata VALUES (?)').run(indexVersion);
      db.exec(
        'CREATE TABLE files (path TEXT PRIMARY KEY, hash TEXT NOT NULL);'
        + 'CREATE TABLE chunks (id INTEGER PRIMARY KEY, path TEXT NOT NULL REFERENCES files(path) ON DELETE CASCADE,'
        + ' start INTEGER NOT NULL, end INTEGER NOT NULL, label TEXT NOT NULL, text TEXT NOT NULL, vector BLOB NOT NULL);'
        + 'CREATE INDEX chunks_path ON chunks(path)',
      );
    }

    const existing = new Map(db.prepare('SELECT path, hash FROM files').all().map(row => [row.path, row.hash]));
    const remove = db.prepare('DELETE FROM files WHERE path = ?');
    const insertFile = db.prepare('INSERT INTO files VALUES (?, ?)');
    const insertChunk = db.prepare('INSERT INTO chunks (path, start, end, label, text, vector) VALUES (?, ?, ?, ?, ?, ?)');
    let indexed = 0;
    let unchanged = 0;
    for (const source of sources) {
      const oldHash = existing.get(source.path);
      existing.delete(source.path);
      if (oldHash === source.hash) {
        unchanged++;
        continue;
      }
      remove.run(source.path);
      insertFile.run(source.path, source.hash);
      const fragments = Array.from(chunks(source.path, source.content));
      for (let offset = 0; offset < fragments.length; offset += 16) {
        const batch = fragments.slice(offset, offset + 16);
        const vectors = await embed(batch.map(chunk => {
          const label = chunk.label ? chunk.label + '\n' : '';
          return 'passage: ' + source.path + '\n' + label + chunk.text;
        }));
        for (const [index, chunk] of batch.entries()) {
          const vector = vectors[index];
          insertChunk.run(source.path, chunk.start, chunk.end, chunk.label, chunk.text,
            new Uint8Array(vector.buffer, vector.byteOffset, vector.byteLength));
        }
      }
      indexed++;
      if (indexed % 50 === 0) progress(indexed);
    }
    for (const path of existing.keys()) remove.run(path);
    const count = db.prepare('SELECT count(*) AS count FROM chunks').get().count;
    db.exec('COMMIT');
    return { indexed, unchanged, removed: existing.size, chunks: count };
  } catch (error) {
    db.exec('ROLLBACK');
    throw error;
  }
}

export function indexIsCurrent(db, sources) {
  const hasMetadata = db.prepare("SELECT 1 FROM sqlite_schema WHERE name = 'metadata' AND type = 'table'").get();
  if (!hasMetadata || db.prepare('SELECT version FROM metadata').get()?.version !== indexVersion) return false;
  const indexed = new Map(db.prepare('SELECT path, hash FROM files').all().map(row => [row.path, row.hash]));
  for (const { path, hash } of sources) {
    if (indexed.get(path) !== hash) return false;
    indexed.delete(path);
  }
  return indexed.size === 0;
}

export function indexRows(db, path) {
  return db.prepare(
    "SELECT path, start, end, label, text, vector FROM chunks WHERE ? = '' OR path = ? OR substr(path, 1, length(?) + 1) = ? || '/'",
  ).iterate(path, path, path, path);
}
