import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('../', import.meta.url));
const requiredVersion = '8.30.1';
const [mode, base, head, ...extra] = process.argv.slice(2);

function run(command, args) {
  const result = spawnSync(command, args, {
    cwd: root,
    encoding: 'utf8',
    maxBuffer: 32 * 1024 * 1024,
  });
  if (result.error) {
    throw new Error(`Не удалось запустить ${command}: ${result.error.code}`);
  }
  return result;
}

function git(args) {
  const result = run('git', args);
  if (result.status !== 0) {
    throw new Error(`Git не смог подготовить список файлов (код ${result.status}).`);
  }
  return result.stdout;
}

function isLocalArtifact(path) {
  const name = path.split('/').at(-1);
  if (name === '.env.example' || name === '.env.sample') return false;

  return /(?:^|\/)(?:\.search-cache|\.codex-worktrees|deploy-logs)\//i.test(path)
    || /^(?:\.env(?:\.|$)|.+(?:-secrets|\.secrets)\.env$|\.test-login\.ps1$|\.?_?test_login\.py$|compose-(?:config|test-).*\.(?:log|txt)$|appsettings(?:\..+)?\.local\.json$)/i.test(name)
    || /\.(?:log|dmp|dump|bak|sqlite3?|db|pfx|p12|pem|key)$/i.test(name);
}

try {
  const staged = mode === '--staged' && base === undefined;
  const sha = /^[a-f0-9]{40}$/i;
  const pullRequest = mode === '--pr' && sha.test(base ?? '') && sha.test(head ?? '') && extra.length === 0;
  if (!staged && !pullRequest) {
    throw new Error('Использование: node scripts/check-publication.mjs --staged | --pr <base-sha> <head-sha>');
  }

  const range = pullRequest ? `${git(['merge-base', base, head]).trim()}..${head}` : null;
  const pathOptions = ['--name-only', '-z', '--diff-filter=ACMT', '--no-renames'];
  const paths = staged
    ? git(['diff', '--cached', ...pathOptions])
    : git(['log', '--format=', '-m', ...pathOptions, range]);
  const blocked = [...new Set(paths.split('\0').filter(isLocalArtifact))].sort();
  for (const path of blocked) {
    console.error(`Локальный артефакт: ${JSON.stringify(path)}`);
  }

  const version = run('gitleaks', ['version']);
  if (version.status !== 0 || version.stdout.trim() !== requiredVersion) {
    throw new Error(`Требуется Gitleaks ${requiredVersion} в PATH.`);
  }

  const scanArgs = staged
    ? ['--pre-commit', '--staged', '--log-opts=--no-ext-diff --no-textconv --no-renames']
    : [`--log-opts=--full-history -m --no-ext-diff --no-textconv --no-renames ${range}`];
  const scan = run('gitleaks', [
    'git', '--config=.gitleaks.toml', '--redact=100', '--no-color', '--no-banner',
    '--ignore-gitleaks-allow', '--verbose', ...scanArgs, '.',
  ]);
  process.stdout.write(scan.stdout);
  process.stderr.write(scan.stderr);
  process.exitCode = blocked.length > 0 || scan.status !== 0 ? 1 : 0;
} catch (error) {
  console.error(error.message);
  process.exitCode = 1;
}
