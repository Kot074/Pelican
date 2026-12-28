import { createHash } from 'node:crypto';
import { existsSync, lstatSync, mkdirSync, readFileSync, readdirSync, realpathSync, renameSync, rmdirSync, rmSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { atomicWrite, bind, git, repo } from './policy.mjs';

const events = ['post-checkout', 'reference-transaction', 'pre-commit'];
const library = ['policy.mjs', 'git-hook.mjs', 'codex.mjs'];
const owner = 'Pelican local workflow hooks';
const here = fileURLToPath(new URL('.', import.meta.url));
const sha = data => createHash('sha256').update(data).digest('hex');

function regularFile(path) {
  return existsSync(path) && lstatSync(path).isFile();
}

function wrapper(event) {
  return [
    '#!/bin/sh', '# ' + owner,
    'here=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd) || exit 1',
    ...(event === 'reference-transaction' ? [
      'if [ "$1" != committed ]; then',
      '  previous="$here/reference-transaction.pelican-previous"',
      '  [ ! -x "$previous" ] || exec "$previous" "$@"',
      '  exit 0',
      'fi',
    ] : []),
    'exec node "$here/pelican-local-hooks/git-hook.mjs" ' + event + ' "$@"',
    '',
  ].join('\n');
}

function json(path) {
  return JSON.parse(readFileSync(path, 'utf8').replace(/^\uFEFF/, ''));
}

function isManagedHook(path, event) {
  return regularFile(path) && readFileSync(path, 'utf8') === wrapper(event);
}

function locations(state) {
  const hooks = join(state.common, 'hooks');
  const effective = resolve(state.root, git(state.root, ['rev-parse', '--git-path', 'hooks']).trim());
  const canonical = path => existsSync(path) ? realpathSync(path) : path;
  const normalized = path => process.platform === 'win32' ? canonical(path).toLowerCase() : canonical(path);
  if (normalized(effective) !== normalized(hooks) || (existsSync(hooks) && !lstatSync(hooks).isDirectory())) {
    throw new Error('Используется другой core.hooksPath. Подключите Pelican к существующим хукам вручную по docs/LocalHooks.md.');
  }
  const settings = join(state.root, '.codex', 'hooks.json');
  const projectDirectory = join(state.root, '.codex');
  if (existsSync(projectDirectory) && !lstatSync(projectDirectory).isDirectory()) {
    throw new Error('Настройки Codex расположены через ссылку или в необычном каталоге.');
  }
  const managed = join(hooks, 'pelican-local-hooks');
  return { hooks, managed, settings, root: state.root };
}

function manifest(directory) {
  if (!existsSync(directory)) return null;
  const path = join(directory, 'manifest.json');
  if (!lstatSync(directory).isDirectory() || !regularFile(path)) throw new Error('Незнакомый каталог локальных хуков.');
  const saved = json(path);
  if (saved.owner !== owner || !saved.files || readdirSync(directory).some(file => file !== 'manifest.json' && !library.includes(file))) {
    throw new Error('Каталог содержит незнакомые файлы. Сохраните их и устраните конфликт вручную.');
  }
  for (const file of library) {
    const target = join(directory, file);
    if (!regularFile(target) || sha(readFileSync(target)) !== saved.files[file]) {
      throw new Error('Установленный файл изменён вручную: ' + file);
    }
  }
  return saved;
}

function codexSettings(paths, removal) {
  const present = existsSync(paths.settings);
  if (present && !regularFile(paths.settings)) throw new Error('Файл настроек Codex не является обычным файлом.');
  if (git(paths.root, ['ls-files', '--', '.codex/hooks.json']).trim()) {
    throw new Error('Конфигурация Codex отслеживается Git. Добавьте или удалите обработчик вручную.');
  }
  const config = present ? json(paths.settings) : { hooks: {} };
  if (!config || typeof config !== 'object' || Array.isArray(config)
    || (config.hooks && (typeof config.hooks !== 'object' || Array.isArray(config.hooks)))) {
    throw new Error('Неизвестный формат настроек Codex.');
  }
  config.hooks ??= {};
  const old = config.hooks.PreToolUse ?? [];
  if (!Array.isArray(old)) throw new Error('Неизвестный формат PreToolUse.');
  const entry = join(paths.managed, 'codex.mjs').replaceAll('\\', '/');
  if (/[\r\n%"$]/.test(entry)) throw new Error('Путь к хуку Codex требует ручной настройки кавычек.');
  const posix = "node '" + entry.replaceAll("'", "'\\''") + "'";
  const revision = sha(Buffer.concat(library.map(file => readFileSync(join(here, file))))).slice(0, 16);
  const windows = 'node "' + entry + '"';
  const group = {
    matcher: '^(Bash|PowerShell|apply_patch|shell_command|exec_command)$',
    hooks: [{ type: 'command', command: posix + ' --revision=' + revision, commandWindows: windows + ' --revision=' + revision,
      timeout: 40, statusMessage: 'Pelican: проверка OpenSpec' }],
  };
  const owns = item => Array.isArray(item?.hooks) && item.hooks.length === 1
    && item.hooks[0].statusMessage === group.hooks[0].statusMessage
    && (item.hooks[0].commandWindows === windows || (item.hooks[0].commandWindows?.startsWith(windows + ' --revision=')
      && /^[a-f0-9]{16}$/.test(item.hooks[0].commandWindows.slice(windows.length + ' --revision='.length))));
  const next = old.filter(item => !owns(item));
  if (!removal) next.push(group);
  if (JSON.stringify(next) === JSON.stringify(old)) return null;
  if (next.length) config.hooks.PreToolUse = next;
  else delete config.hooks.PreToolUse;
  return { config, present };
}

function writeSettings(paths, data, hadCodexConfig, removal) {
  if (!data) return;
  if (removal && !hadCodexConfig && Object.keys(data.config).length === 1
    && Object.keys(data.config.hooks).length === 0) {
    rmSync(paths.settings);
    return;
  }
  mkdirSync(join(paths.root, '.codex'), { recursive: true });
  atomicWrite(paths.settings, JSON.stringify(data.config, null, 2) + '\n');
}

function install(state, removal) {
  const paths = locations(state);
  const saved = manifest(paths.managed);
  const knownWorktrees = new Set(git(state.root, ['worktree', 'list', '--porcelain', '-z'])
    .split('\0').filter(field => field.startsWith('worktree '))
    .map(field => resolve(field.slice('worktree '.length)))
    .map(path => existsSync(path) ? realpathSync(path) : path));
  const registrations = Object.fromEntries(Object.entries(saved?.registrations ?? {})
    .filter(([root]) => knownWorktrees.has(root)));
  const settings = codexSettings(paths, removal);
  for (const event of events) {
    const path = join(paths.hooks, event);
    const previous = path + '.pelican-previous';
    if (existsSync(previous) && !isManagedHook(path, event)) {
      throw new Error('Конфликт с сохранённым обработчиком ' + event + '.');
    }
    if (!removal && existsSync(path) && !regularFile(path)) {
      throw new Error('Обработчик ' + event + ' требует ручного подключения.');
    }
  }

  if (removal) {
    if (!saved) return;
    writeSettings(paths, settings, registrations[state.root], true);
    delete registrations[state.root];
    if (Object.keys(registrations).length) {
      atomicWrite(join(paths.managed, 'manifest.json'), JSON.stringify({ ...saved, registrations }, null, 2) + '\n');
      console.log('Хук Codex удалён для этого дерева. Общие Git-хуки используются в другом worktree.');
      return;
    }
    for (const event of events) {
      const path = join(paths.hooks, event);
      const previous = path + '.pelican-previous';
      if (!isManagedHook(path, event)) continue;
      if (existsSync(previous)) renameSync(previous, path);
      else rmSync(path);
    }
    for (const file of [...library, 'manifest.json']) rmSync(join(paths.managed, file));
    rmdirSync(paths.managed);
    console.log('Локальные хуки Pelican удалены.');
    return;
  }

  mkdirSync(paths.managed, { recursive: true });
  const files = {};
  for (const file of library) {
    const source = readFileSync(join(here, file));
    files[file] = sha(source);
    if (files[file] !== saved?.files[file]) atomicWrite(join(paths.managed, file), source);
  }
  registrations[state.root] ??= settings?.present ?? existsSync(paths.settings);
  const installed = { owner, files, registrations };
  if (JSON.stringify(saved) !== JSON.stringify(installed)) {
    atomicWrite(join(paths.managed, 'manifest.json'), JSON.stringify(installed, null, 2) + '\n');
  }

  for (const event of events) {
    const path = join(paths.hooks, event);
    if (isManagedHook(path, event)) continue;
    const previous = path + '.pelican-previous';
    if (existsSync(path)) renameSync(path, previous);
    try {
      atomicWrite(path, wrapper(event), 0o755);
    } catch (error) {
      if (existsSync(previous)) renameSync(previous, path);
      throw error;
    }
  }
  writeSettings(paths, settings, registrations[state.root], false);
  console.log('Локальные Git-хуки установлены. Проверьте проектный Codex-хук через Review hooks или /hooks.');
}

try {
  const [command, arg, ...extra] = process.argv.slice(2);
  const state = repo(process.cwd());
  if (command === 'bind' && arg && !extra.length) {
    bind(state, arg);
    console.log('OpenSpec привязан к ' + state.branch + '.');
  } else if (['install', 'uninstall'].includes(command) && !arg) {
    install(state, command === 'uninstall');
  } else {
    throw new Error('Использование: node tools/local-hooks/setup.mjs install | uninstall | bind <change>');
  }
} catch (error) {
  console.error('Pelican: ' + error.message);
  process.exitCode = 1;
}
