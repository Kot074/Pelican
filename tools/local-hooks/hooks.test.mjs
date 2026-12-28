import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { chmodSync, cpSync, existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { test } from 'node:test';
import { classify } from './codex.mjs';

const project = fileURLToPath(new URL('../..', import.meta.url));

function execute(command, args, cwd, options = {}) {
  const result = spawnSync(command, args, { cwd, encoding: 'utf8', ...options });
  if (result.error) throw result.error;
  return { ...result, output: result.stdout + result.stderr };
}

function ok(result) {
  assert.equal(result.status, 0, result.output);
  return result.stdout.trim();
}

test('distinguishes known shell mutations, patch targets and ordinary diagnostics', () => {
  assert.deepEqual(classify('Bash', 'Get-Content -LiteralPath AGENTS.md'), []);
  assert.deepEqual(classify('Bash', 'git worktree add -b codex/demo repo refs/heads/develop'), []);
  assert.deepEqual(classify('Bash', 'openspec new change demo'), []);
  assert.deepEqual(classify('Bash', "Set-Content -LiteralPath 'openspec/changes/demo/tasks.md' -Value example"),
    ['openspec/changes/demo/tasks.md']);
  assert.deepEqual(classify('Bash', 'Remove-Item -LiteralPath $name'), [null]);
  assert.deepEqual(classify('Bash', `pwsh -NoProfile -Command "Set-Content -LiteralPath 'src/a.cs' -Value sample"`), ['src/a.cs']);
  assert.deepEqual(classify('Bash', 'Get-Content file > output.log'), [null]);
  assert.deepEqual(classify('apply_patch', '*** Update File: src/a.cs\n*** Move to: src/b.cs\n'),
    ['src/a.cs', 'src/b.cs']);
});

test('exercises installed hooks through Git, staged Gitleaks and OpenSpec', () => {
  const workspace = mkdtempSync(join(tmpdir(), 'pelican hooks '));
  const root = join(workspace, 'main');
  const linked = join(workspace, 'linked');
  mkdirSync(root);
  const git = (...args) => execute('git', args, root);
  const node = (...args) => execute(process.execPath, args, root);
  const write = (path, data) => {
    mkdirSync(join(root, path, '..'), { recursive: true });
    writeFileSync(join(root, path), data);
  };

  try {
    ok(git('init', '-q', '-b', 'develop'));
    ok(git('config', 'user.name', 'Pelican hook fixture'));
    ok(git('config', 'user.email', 'fixtures@example.invalid'));
    ok(git('config', 'commit.gpgsign', 'false'));
    ok(git('config', 'core.hooksPath', join(root, '.git', 'hooks')));
    cpSync(join(project, 'tools', 'local-hooks'), join(root, 'tools', 'local-hooks'), { recursive: true });
    cpSync(join(project, 'scripts', 'check-publication.mjs'), join(root, 'scanner.mjs'));
    mkdirSync(join(root, 'scripts'));
    cpSync(join(root, 'scanner.mjs'), join(root, 'scripts', 'check-publication.mjs'));
    rmSync(join(root, 'scanner.mjs'));
    cpSync(join(project, '.gitleaks.toml'), join(root, '.gitleaks.toml'));
    write('.gitignore', '/.search-cache/\n/.codex/\n');
    write('src/feature.cs', 'class Fixture {}\n');
    write('tools/repo-search/search.mjs', [
      "import { appendFileSync, existsSync } from 'node:fs';",
      "switch (process.argv[2]) { case 'ensure':",
      "if (existsSync('.search-cache/fail')) process.exit(1);",
      "appendFileSync('.search-cache/refresh', process.cwd() + '\\n');",
      '}',
    ].join('\n'));
    write('tools/repo-search/bootstrap.mjs', [
      "import { mkdirSync } from 'node:fs';",
      "mkdirSync('.search-cache/models', { recursive:true });",
      "mkdirSync('tools/repo-search/node_modules/@huggingface/transformers', { recursive:true });",
    ].join('\n') + "\nimport { writeFileSync } from 'node:fs';\nwriteFileSync('tools/repo-search/node_modules/@huggingface/transformers/package.json','{}');\n");
    write('.gitignore', '/.search-cache/\n/.codex/\nnode_modules/\n');
    ok(git('add', '.'));
    ok(git('commit', '-qm', 'Fixture'));
    const original = '#!/bin/sh\nmkdir -p .search-cache\nprintf previous > .search-cache/previous\n';
    const originalPath = join(root, '.git', 'hooks', 'post-checkout');
    writeFileSync(originalPath, original);
    chmodSync(originalPath, 0o755);
    const previousReference = '#!/bin/sh\ncommon=$(git rev-parse --path-format=absolute --git-common-dir) || exit 1\ncat >> "$common/previous-reference-input"\n';
    const referencePath = join(root, '.git', 'hooks', 'reference-transaction');
    writeFileSync(referencePath, previousReference);
    chmodSync(referencePath, 0o755);
    write('.codex/hooks.json', JSON.stringify({ hooks: { Stop: [{ hooks: [{ type: 'command', command: 'echo fixture' }] }] } }));
    const setup = (...args) => node('tools/local-hooks/setup.mjs', ...args);
    ok(setup('install'));
    const initialConfig = readFileSync(join(root, '.codex', 'hooks.json'), 'utf8');
    ok(setup('install'));
    assert.equal(readFileSync(join(root, '.codex', 'hooks.json'), 'utf8'), initialConfig);
    assert.equal(JSON.parse(initialConfig).hooks.PreToolUse.length, 1);
    assert.ok(JSON.parse(initialConfig).hooks.Stop);
    assert.equal(readFileSync(originalPath + '.pelican-previous', 'utf8'), original);
    ok(git('switch', '-qc', 'codex/fixture'));
    assert.equal(readFileSync(join(root, '.search-cache', 'previous'), 'utf8'), 'previous');

    const hookFile = join(root, '.git', 'hooks', 'pelican-local-hooks', 'codex.mjs');
    const guard = (tool, command, cwd = root) => {
      const result = ok(execute(process.execPath, [hookFile], root, {
        input: JSON.stringify({ cwd, tool_name: tool, tool_input: { command } }),
      }));
      return result ? JSON.parse(result).hookSpecificOutput.permissionDecision : 'allow';
    };
    assert.equal(guard('Bash', 'Get-Content src/feature.cs'), 'allow');
    assert.equal(guard('Bash', 'Set-Content src/feature.cs -Value example'), 'deny');
    assert.equal(guard('apply_patch', '*** Delete File: src/feature.cs'), 'deny');
    assert.equal(guard('apply_patch', '*** Add File: openspec/changes/fixture-task/tasks.md'), 'allow');

    write('src/feature.cs', 'class Fixture { }\n');
    ok(git('add', '.'));
    const rejected = git('commit', '-qm', 'Missing change');
    assert.notEqual(rejected.status, 0);
    assert.match(rejected.output, /bind <change>/);
    write('openspec/changes/fixture-task/.openspec.yaml', 'schema: spec-driven\n');
    write('openspec/changes/fixture-task/proposal.md', '## Why\n\nFixture.\n');
    write('openspec/changes/fixture-task/tasks.md', '## 1. Fixture\n\n- [ ] 1.1 Complete after acceptance.\n');
    write('openspec/changes/fixture-task/specs/fixture/spec.md', [
      '## Purpose', '', 'Exercise a staged OpenSpec archive in an isolated Git repository.', '',
      '## ADDED Requirements', '', '### Requirement: Fixture workflow', '',
      'The fixture MUST pass.', '', '#### Scenario: Fixture checked', '',
      '- **WHEN** a fixture runs', '- **THEN** it passes', '',
    ].join('\n'));
    assert.equal(guard('Bash', 'Set-Content src/feature.cs -Value example'), 'deny');
    ok(setup('bind', 'fixture-task'));
    assert.equal(guard('Bash', 'Set-Content src/feature.cs -Value example'), 'allow');

    const synthetic = ['Synthetic', 'Fixture', 'Credential723'].join('');
    write('docker-compose.yml', 'POSTGRES_PASSWORD: ' + synthetic + '\n');
    ok(git('add', '.'));
    const leak = git('commit', '-qm', 'Synthetic leak');
    assert.notEqual(leak.status, 0);
    assert.match(leak.output, /pelican-config-credential/);
    assert.ok(!leak.output.includes(synthetic), 'staged scanner masks the synthetic credential');
    ok(git('rm', '-f', 'docker-compose.yml'));
    write('local-secrets.env', 'fixture content\n');
    ok(git('add', 'local-secrets.env'));
    const forbidden = git('commit', '-qm', 'Forbidden artifact');
    assert.notEqual(forbidden.status, 0);
    assert.match(forbidden.output, /local-secrets\.env/);
    ok(git('rm', '-f', 'local-secrets.env'));
    const missingScanner = execute('git', ['commit', '-qm', 'Unavailable scanner'], root, {
      env: { ...process.env, PATH: process.env.PATH.split(process.platform === 'win32' ? ';' : ':')
        .filter(path => !existsSync(join(path, process.platform === 'win32' ? 'gitleaks.exe' : 'gitleaks')))
        .join(process.platform === 'win32' ? ';' : ':') },
    });
    assert.notEqual(missingScanner.status, 0);
    assert.match(missingScanner.output, /gitleaks/i);
    ok(git('commit', '-qm', 'Intermediate OpenSpec change'));

    write('openspec/changes/fixture-task/tasks.md', '## 1. Fixture\n\n- [x] 1.1 Completed.\n');
    const archive = process.platform === 'win32'
      ? ['cmd.exe', ['/d', '/c', 'openspec', 'archive', 'fixture-task']]
      : ['openspec', ['archive', 'fixture-task']];
    ok(execute(...archive, root, { input: 'y\n' }));
    const validate = process.platform === 'win32'
      ? ['cmd.exe', ['/d', '/c', 'openspec', 'validate', 'fixture', '--type', 'spec', '--strict']]
      : ['openspec', ['validate', 'fixture', '--type', 'spec', '--strict']];
    ok(execute(...validate, root));
    ok(git('add', '-A'));
    ok(git('commit', '-qm', 'Close the fixture change'));
    write('src/feature.cs', 'class AnotherFixture {}\n');
    ok(git('add', 'src/feature.cs'));
    assert.notEqual(git('commit', '-qm', 'Reuse old archive').status, 0);
    ok(git('restore', '--staged', '--worktree', 'src/feature.cs'));

    // The branch checked out in the linked tree is the only develop that gets indexed.
    ok(git('worktree', 'add', '-q', linked, 'develop'));
    assert.equal(guard('apply_patch', '*** Update File: src/feature.cs', linked), 'deny');
    assert.equal(guard('apply_patch', '*** Update File: ' + join(linked, 'src', 'feature.cs')), 'deny');
    ok(execute('git', ['merge', '--ff-only', 'codex/fixture'], linked));
    assert.ok(existsSync(join(linked, '.search-cache', 'refresh')));
    assert.ok(!existsSync(join(root, '.search-cache', 'refresh')));
    assert.match(readFileSync(join(root, '.git', 'previous-reference-input'), 'utf8'), /refs\/heads\/develop/);
    writeFileSync(join(linked, '.search-cache', 'fail'), '');
    const reset = execute('git', ['reset', '--hard', 'HEAD~1'], linked);
    assert.match(reset.output, /Поисковый индекс не подтверждён/);

    ok(execute(process.execPath, ['tools/local-hooks/setup.mjs', 'install'], linked));
    assert.ok(existsSync(join(linked, '.codex', 'hooks.json')));
    ok(setup('uninstall'));
    assert.ok(existsSync(join(root, '.git', 'hooks', 'pre-commit')));
    ok(execute(process.execPath, ['tools/local-hooks/setup.mjs', 'uninstall'], linked));
    ok(setup('uninstall'));
    assert.equal(readFileSync(originalPath, 'utf8'), original);
    assert.equal(readFileSync(referencePath, 'utf8'), previousReference);
    assert.ok(!existsSync(join(root, '.git', 'hooks', 'pre-commit')));
    const restored = JSON.parse(readFileSync(join(root, '.codex', 'hooks.json'), 'utf8'));
    assert.ok(restored.hooks.Stop);
    assert.ok(!restored.hooks.PreToolUse);
  } finally {
    rmSync(workspace, { recursive: true, force: true });
  }
});
