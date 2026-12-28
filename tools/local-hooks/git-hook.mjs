import { existsSync, readFileSync, statSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { git, repo, run, checkCommit } from './policy.mjs';

const [event, ...args] = process.argv.slice(2);
const area = dirname(fileURLToPath(import.meta.url));
const root = process.cwd();
const input = event === 'reference-transaction' ? readFileSync(0) : undefined;

function previous() {
  const file = join(dirname(area), event + '.pelican-previous');
  if (!existsSync(file) || (process.platform !== 'win32' && !(statSync(file).mode & 0o111))) return;
  run('sh', ['-c', 'exec "$@"', 'pelican-previous-hook', file, ...args], {
    stdio: [input ? 'pipe' : 'inherit', 'inherit', 'inherit'], input,
  });
}

function cleanGitEnvironment() {
  const env = { ...process.env };
  for (const key of git(root, ['rev-parse', '--local-env-vars']).trim().split(/\r?\n/)) delete env[key];
  return env;
}

function refresh(directory, env = process.env) {
  const search = join(directory, 'tools', 'repo-search');
  const entry = join(search, 'search.mjs');
  if (!existsSync(entry)) return;
  const dependencies = join(search, 'node_modules', '@huggingface', 'transformers', 'package.json');
  const models = join(directory, '.search-cache', 'models');
  if (!existsSync(dependencies) || !existsSync(models)) {
    run(process.execPath, [join(search, 'bootstrap.mjs'), directory], { cwd: directory, env, stdio: 'inherit' });
    return;
  }
  const command = readFileSync(entry, 'utf8').includes("case 'ensure':") ? 'ensure' : 'index';
  run(process.execPath, [entry, command], { cwd: directory, env, stdio: 'inherit' });
}

function developRoot(env) {
  const listing = git(root, ['worktree', 'list', '--porcelain', '-z'], env);
  for (const record of listing.split('\0\0')) {
    const fields = record.split('\0');
    if (fields.includes('branch refs/heads/develop')) return fields[0].slice('worktree '.length);
  }
  return undefined;
}

try {
  previous();
  switch (event) {
    case 'pre-commit':
      run(process.execPath, [join(root, 'scripts', 'check-publication.mjs'), '--staged'], { stdio: 'inherit' });
      checkCommit(repo(root));
      break;
    case 'post-checkout':
      if (args[2] === '1') refresh(root, cleanGitEnvironment());
      break;
    case 'reference-transaction':
      if (args[0] === 'committed' && input.toString('utf8').split('\n').some(line =>
        /^[a-f0-9]+ (?!0+ )[a-f0-9]+ refs\/heads\/develop$/.test(line))) {
        const env = cleanGitEnvironment();
        const develop = developRoot(env);
        if (develop && git(develop, ['branch', '--show-current'], env).trim() === 'develop') {
          refresh(develop, env);
        }
      }
      break;
    default:
      throw new Error('Неизвестное событие Git.');
  }
} catch (error) {
  const message = event === 'pre-commit' ? 'Коммит заблокирован' : 'Поисковый индекс не подтверждён как актуальный';
  console.error('Pelican: ' + message + '. ' + error.message);
  process.exitCode = 1;
}
