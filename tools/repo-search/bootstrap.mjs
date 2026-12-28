import { execFileSync } from 'node:child_process';
import { closeSync, cpSync, existsSync, mkdirSync, openSync, readFileSync, unlinkSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { backup, DatabaseSync } from 'node:sqlite';

const root = resolve(process.argv[2] ?? '.');
const worktrees = execFileSync('git', ['worktree', 'list', '--porcelain', '-z'], {
  cwd: root,
  encoding: 'utf8',
}).split('\0\0').map(record => record.split('\0'));
const source = worktrees[0][0].slice('worktree '.length);
const tool = 'tools/repo-search';
const cache = '.search-cache';
const entry = join(root, tool, 'search.mjs');
const dependencies = join(tool, 'node_modules');
const transformers = join(dependencies, '@huggingface', 'transformers', 'package.json');
const lock = join(tool, 'package-lock.json');
const models = join(cache, 'models');
const index = join(cache, 'index.sqlite');

function runSearch(...args) {
  execFileSync(process.execPath, [entry, ...args], { cwd: root, stdio: 'inherit' });
}

function findSeed() {
  const head = execFileSync('git', ['rev-parse', 'HEAD'], { cwd: root, encoding: 'utf8' }).trim();
  const candidates = [
    worktrees.find(record => record.includes('branch refs/heads/develop')),
    worktrees.find(record => record.includes('branch refs/heads/master')),
    worktrees[0],
  ].filter(Boolean);
  let best;
  for (const [location, revision] of new Set(candidates)) {
    const seed = join(location.slice('worktree '.length), index);
    if (!existsSync(seed) || !revision?.startsWith('HEAD ')) continue;
    const commit = revision.slice('HEAD '.length);
    if (commit === head) return seed;
    const changes = execFileSync('git', ['diff', '--name-only', '-z', commit, head, '--'], {
      cwd: root,
      encoding: 'utf8',
    }).split('\0').length;
    if (!best || changes < best.changes) best = { seed, changes };
  }
  return best?.seed;
}

if (existsSync(entry)) {
  mkdirSync(join(root, cache), { recursive: true });
  const lockPath = join(root, cache, 'bootstrap.lock');
  let handle;
  try {
    handle = openSync(lockPath, 'wx');
  } catch (error) {
    if (error.code !== 'EEXIST') throw error;
    throw new Error('Bootstrap этого рабочего дерева уже выполняется или оставил блокировку в .search-cache/bootstrap.lock.');
  }
  try {
    if (!existsSync(join(root, transformers))) {
      if (existsSync(join(source, transformers))
          && readFileSync(join(source, lock)).equals(readFileSync(join(root, lock)))) {
        cpSync(join(source, dependencies), join(root, dependencies), {
          recursive: true,
          verbatimSymlinks: true,
        });
      } else {
        execFileSync('npm', ['ci'], {
          cwd: join(root, tool),
          shell: process.platform === 'win32',
          stdio: 'inherit',
        });
      }
    }

    if (!existsSync(join(root, models))) {
      if (existsSync(join(source, models))) {
        cpSync(join(source, models), join(root, models), { recursive: true });
      } else {
        runSearch('setup');
      }
    }

    if (!existsSync(join(root, index))) {
      const seedPath = findSeed();
      if (seedPath) {
        const seed = new DatabaseSync(seedPath, { readOnly: true });
        try {
          await backup(seed, join(root, index));
        } finally {
          seed.close();
        }
      }
    }

    runSearch('index');
  } finally {
    closeSync(handle);
    unlinkSync(lockPath);
  }
}
