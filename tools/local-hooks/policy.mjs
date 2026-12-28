import { spawnSync } from 'node:child_process';
import { existsSync, lstatSync, mkdirSync, mkdtempSync, readFileSync, realpathSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, isAbsolute, join, relative, resolve, sep } from 'node:path';

const changeName = /^[a-z0-9]+(?:-[a-z0-9]+)*$/;
const protectedBranches = new Set(['develop', 'master']);
const bindingFile = 'pelican-openspec.json';

export function run(command, args, options = {}) {
  const result = spawnSync(command, args, { maxBuffer: 32 * 1024 * 1024, ...options });
  if (result.error || result.status !== 0) {
    throw new Error(command + ' завершился ошибкой' + (result.status === null ? '.' : ' (код ' + result.status + ').'));
  }
  return result.stdout;
}

export function git(cwd, args, env = process.env) {
  return run('git', args, { cwd, env, encoding: 'utf8' });
}

export function repo(cwd) {
  return {
    root: realpathSync(git(cwd, ['rev-parse', '--show-toplevel']).trim()),
    directory: realpathSync(git(cwd, ['rev-parse', '--absolute-git-dir']).trim()),
    common: realpathSync(git(cwd, ['rev-parse', '--path-format=absolute', '--git-common-dir']).trim()),
    branch: git(cwd, ['branch', '--show-current']).trim(),
  };
}

export function isInside(root, target) {
  const path = relative(root, target);
  return !isAbsolute(path) && path !== '..' && !path.startsWith('..' + sep);
}

export function atomicWrite(file, text, mode = 0o644) {
  const temporary = file + '.pelican-' + process.pid;
  writeFileSync(temporary, text, { mode, flag: 'wx' });
  try {
    renameSync(temporary, file);
  } finally {
    rmSync(temporary, { force: true });
  }
}

function openspec(cwd, name, type) {
  if (!changeName.test(name)) throw new Error('Недопустимое имя OpenSpec.');
  const args = ['openspec', 'validate', name, '--type', type, '--strict'];
  try {
    if (process.platform === 'win32') {
      run('cmd.exe', ['/d', '/c', ...args], { cwd });
    } else {
      run(args[0], args.slice(1), { cwd });
    }
  } catch {
    throw new Error('Проверка OpenSpec не прошла. Выполните openspec validate ' + name + ' --type ' + type + ' --strict.');
  }
}

function workingBranch(state) {
  if (!state.branch || protectedBranches.has(state.branch)) {
    throw new Error('Правки Pelican требуют отдельной рабочей ветки.');
  }
}

export function bind(state, change) {
  workingBranch(state);
  if (!changeName.test(change ?? '')) throw new Error('Укажите имя активного OpenSpec change.');
  const path = join(state.root, 'openspec', 'changes', change, 'proposal.md');
  if (!existsSync(path) || !isInside(state.root, realpathSync(path))) {
    throw new Error('Change отсутствует в текущем рабочем дереве.');
  }
  openspec(state.root, change, 'change');
  atomicWrite(join(state.directory, bindingFile), JSON.stringify({
    root: state.root, branch: state.branch, change,
  }) + '\n');
}

export function readBinding(state) {
  workingBranch(state);
  let binding;
  try {
    binding = JSON.parse(readFileSync(join(state.directory, bindingFile), 'utf8'));
  } catch {
    throw new Error('Привяжите change: node tools/local-hooks/setup.mjs bind <change>.');
  }
  if (binding.root !== state.root || binding.branch !== state.branch || !changeName.test(binding.change ?? '')) {
    throw new Error('Привязка OpenSpec относится к другому рабочему дереву или ветке.');
  }
  return binding.change;
}

export function checkEdit(state) {
  const change = readBinding(state);
  openspec(state.root, change, 'change');
}

function names(data) {
  return data.split('\0').filter(Boolean);
}

export function hotfixPaths(state, conflicts = false) {
  if (state.branch !== 'develop') return null;
  try {
    const picked = git(state.root, ['rev-parse', '--verify', 'CHERRY_PICK_HEAD']).trim();
    git(state.root, ['merge-base', '--is-ancestor', picked, 'refs/heads/master']);
    const source = new Set(names(git(state.root, [
      'diff-tree', '--root', '--no-commit-id', '-r', '--name-only', '-z', '--no-renames', picked,
    ])));
    const affected = names(git(state.root, [
      'diff', ...(conflicts ? ['--diff-filter=U'] : ['--cached']), '--name-only', '-z', '--no-renames',
    ]));
    return affected.every(path => source.has(path)) ? new Set(affected) : null;
  } catch {
    return null;
  }
}

function stagedFiles(root, ...paths) {
  return names(git(root, ['ls-files', '--cached', '-z', '--', ...paths]));
}

function readIndex(root, path) {
  return run('git', ['show', ':' + path], { cwd: root });
}

function copyStaged(root, temporary, path, destination = path) {
  const target = resolve(temporary, destination);
  if (!isInside(temporary, target)) throw new Error('Некорректный путь артефакта OpenSpec.');
  mkdirSync(dirname(target), { recursive: true });
  writeFileSync(target, readIndex(root, path));
}

export function checkCommit(state) {
  if (hotfixPaths(state)) return;
  const change = readBinding(state);
  const active = 'openspec/changes/' + change;
  const pathList = stagedFiles(state.root, active, 'openspec/specs', 'openspec/config.yaml');
  let source = active;
  if (!pathList.includes(active + '/proposal.md')) {
    const added = names(git(state.root, ['diff', '--cached', '--diff-filter=A', '--no-renames', '--name-only', '-z']));
    const archives = added.filter(path => /^openspec\/changes\/archive\/\d{4}-\d{2}-\d{2}-/.test(path)
      && path.endsWith('-' + change + '/proposal.md')
      && /^openspec\/changes\/archive\/[^/]+\/proposal\.md$/.test(path));
    if (archives.length !== 1) throw new Error('Staged-набор должен содержать привязанный change или его новый архив.');
    source = dirname(archives[0]).replaceAll('\\', '/');
  }

  const temporary = mkdtempSync(join(tmpdir(), 'pelican-openspec-'));
  try {
    for (const path of pathList.filter(path => !path.startsWith(active + '/'))) {
      copyStaged(state.root, temporary, path);
    }
    const artifacts = stagedFiles(state.root, source);
    for (const path of artifacts) copyStaged(state.root, temporary, path, active + path.slice(source.length));
    openspec(temporary, change, 'change');
    if (source !== active) {
      const tasks = artifacts.find(path => path === source + '/tasks.md');
      if (!tasks || /^\s*-\s+\[ \]/m.test(readIndex(state.root, tasks).toString('utf8'))) {
        throw new Error('В staged-архиве OpenSpec есть незавершённые задачи.');
      }
      const stagedChanges = new Set(names(git(state.root, ['diff', '--cached', '--name-only', '-z'])));
      for (const path of artifacts) {
        const capability = /^\/specs\/([^/]+)\/spec\.md$/.exec(path.slice(source.length))?.[1];
        if (!capability) continue;
        if (!stagedChanges.has('openspec/specs/' + capability + '/spec.md')) {
          throw new Error('Включите обновлённую спецификацию OpenSpec в staged-набор: ' + capability);
        }
        openspec(temporary, capability, 'spec');
      }
    }
  } finally {
    rmSync(temporary, { recursive: true, force: true });
  }
}

export function resolvedTarget(cwd, target) {
  if (typeof target !== 'string' || /[?*\0]/.test(target)) return null;
  const path = resolve(cwd, target);
  let parent = path;
  while (!existsSync(parent)) {
    const next = dirname(parent);
    if (next === parent) return null;
    parent = next;
  }
  const real = realpathSync(parent);
  const physical = resolve(real, relative(parent, path));
  if (existsSync(path) && lstatSync(path).isSymbolicLink()) return null;
  return physical;
}
