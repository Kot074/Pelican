import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { mkdtempSync, mkdirSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { DatabaseSync } from 'node:sqlite';
import { test } from 'node:test';
import { chunks, maxChunkChars } from './chunks.mjs';
import { indexIsCurrent, indexRows, indexVersion, repositorySources, updateIndex } from './index.mjs';
import { searchResults } from './ranking.mjs';

test('divides Markdown at headings outside fenced code and preserves CRLF line ranges', () => {
  const source = [
    '# Требование', 'Описание.', '', '~~~md', '# Sample', '~~~', '',
    'Сценарий', '--------', 'Проверка.', '## Итог', 'Готово.',
  ].join('\r\n');
  const sections = [...chunks('spec.md', source)];
  assert.deepEqual(sections.map(({ start, end, label }) => [start, end, label]), [
    [1, 7, 'Требование'], [8, 10, 'Сценарий'], [11, 12, 'Итог'],
  ]);
  assert.match(sections[0].text, /# Sample/);
});

test('keeps multiline methods together, ignoring braces in comments and strings', () => {
  const text = [
    'public class Demo', '{', '    /// <summary>First method</summary>',
    '    public string Read(', '        string input)', '    {', '        // }',
    '        return "{" + input;', '    }', '',
    '    public void Write() { }', '}',
  ].join('\n');
  const parts = [...chunks('Demo.cs', text)];
  assert.deepEqual(parts.map(({ start, end, label }) => [start, end, label]), [
    [1, 2, 'Demo'], [3, 10, 'Read'], [11, 12, 'Write'],
  ]);
  assert.match(parts[1].text, /return "\{" \+ input;/);
});

test('bounds oversized sections and retains the end of very long lines', () => {
  const long = '🙂'.repeat(maxChunkChars * 2);
  const text = '# Title\n' + 'x\n'.repeat(65) + long + '\nend';
  const parts = [...chunks('doc.md', text)];
  assert.ok(parts.every(part => part.text.length <= maxChunkChars));
  assert.equal(parts.at(-1).text, 'end');
  const longLineParts = parts.filter(part => part.start === 67 && part.end === 67);
  assert.equal(longLineParts.map(part => part.text).join(''), long);
  assert.ok(parts.every(part => part.label === 'Title'));
});

function row(path, text, semantic, { start = 1, end = start, label = '' } = {}) {
  return { path, text, semantic, start, end, label };
}

test('hybrid search promotes exact declarations, paths and complete routes', () => {
  const input = [
    row('docs/Auth.md', 'Refresh the credentials for the current user.', 0.94),
    row('src/service.spec.ts', 'client.renewWidgetState();', 0.88),
    row('src/service.ts', '  renewWidgetState(): Observable<User> {', 0.69, { start: 17 }),
    row('src/api.cs', '[HttpPost("/api/users/credentials")]', 0.74),
    row('src/other.cs', '[HttpPost("/api/users/credentials-extra")]', 0.90),
  ];
  assert.equal(searchResults(input, 'renewWidgetState', 1)[0].path, 'src/service.ts');
  assert.equal(searchResults(input, 'src/service.ts', 1)[0].path, 'src/service.ts');
  assert.equal(searchResults(input, '/api/users/credentials', 1)[0].path, 'src/api.cs');
  assert.equal(searchResults(input, 'возобновление входа', 1)[0].path, 'docs/Auth.md');
});

test('prioritizes relevant OpenSpec or sources depending on intent', () => {
  const input = [
    row('docs/Email.md', 'mail delivery', 0.93),
    row('src/Mail.cs', 'mail delivery', 0.91),
    row('openspec/specs/mail/spec.md', 'mail delivery', 0.90),
  ];
  assert.match(searchResults(input, 'requirements for mail delivery', 1)[0].path, /^openspec/);
  assert.equal(searchResults(input, 'mail delivery implementation', 1)[0].path, 'src/Mail.cs');
});

test('uses identifiers from relevant current specifications to find implementation', () => {
  const input = [
    row('openspec/specs/startup/spec.md', 'Старт приложения и параметр `BootstrapAccount`.', 0.9),
    row('src/Other.cs', 'void ConfigureDefaults() { }', 0.89),
    row('src/Startup.cs', 'void ReadOptions() { var options = BootstrapAccountSettings.Load(); }', 0.87),
  ];
  assert.equal(searchResults(input, 'Где реализован старт приложения?', 1)[0].path, 'src/Startup.cs');
});

test('adapts to coverage, respects the context budget and honors an explicit limit', () => {
  const input = Array.from({ length: 10 }, (_, index) =>
    row('src/' + index + '.cs', 'Отрывок '.repeat(174), 0.90 - index / 1000));
  const results = searchResults(input, 'поиск подходящего материала', undefined);
  assert.equal(results.length, 4);
  assert.ok(results.reduce((size, result) => size + input.find(row => row.path === result.path).text.length, 0) <= 6000);
  assert.equal(searchResults(input, 'поиск подходящего материала', 8).length, 8);
  assert.equal(searchResults(input, 'Отрывок', undefined).length, 3);

  const sameLine = [row('src/file.cs', 'first', 0.9), row('src/file.cs', 'second', 0.8)];
  assert.equal(searchResults(sameLine, 'first', 2).length, 1);
});

test('filters repository files before reading them, including forced-tracked sensitive names', () => {
  const root = mkdtempSync(join(tmpdir(), 'pelican-repo-search-'));
  const git = (...args) => execFileSync('git', args, { cwd: root, stdio: 'pipe' });
  try {
    git('init', '-q');
    writeFileSync(join(root, '.gitignore'), 'ignored.md\n');
    mkdirSync(join(root, 'openspec', 'changes', 'archive'), { recursive: true });
    const files = {
      'Readme.md': 'normal',
      'ignored.md': 'ignored',
      'appsettings.Development.json': '{}',
      'team-secrets.txt': 'excluded',
      'compose-test-config-output.txt': 'excluded',
      'openspec/changes/archive/old.md': 'archived',
      'invalid.md': Buffer.from([0xff]),
      'binary.txt': Buffer.from([0]),
    };
    for (const [path, content] of Object.entries(files)) writeFileSync(join(root, path), content);
    git('add', '-f', 'team-secrets.txt');
    assert.deepEqual([...repositorySources(root)].map(source => source.path).sort(), ['.gitignore', 'Readme.md']);
  } finally {
    rmSync(root, { recursive: true, force: true });
  }
});

test('rebuilds incompatible SQLite indexes, reuses unchanged rows and applies path filters', async () => {
  const db = new DatabaseSync(':memory:', { enableForeignKeyConstraints: true });
  const a = { path: 'src/One.cs', content: 'class One {}', hash: 'a' };
  const b = { path: 'src-extra/Two.cs', content: 'class Two {}', hash: 'b' };
  const c = { path: 'src/Three.cs', content: 'class Three {}', hash: 'c' };
  const inputs = [];
  const embed = async batch => {
    inputs.push(...batch);
    return batch.map(() => Float32Array.of(1));
  };
  try {
    db.exec("CREATE TABLE metadata (version TEXT NOT NULL); INSERT INTO metadata VALUES ('old');"
      + 'CREATE TABLE files (path TEXT PRIMARY KEY, hash TEXT); CREATE TABLE chunks (text TEXT)');
    assert.deepEqual(await updateIndex(db, [a, b], embed), { indexed: 2, unchanged: 0, removed: 0, chunks: 2 });
    assert.equal(db.prepare('SELECT version FROM metadata').get().version, indexVersion);
    assert.equal(indexIsCurrent(db, [a, b]), true);
    assert.equal(indexIsCurrent(db, [a]), false);
    assert.equal(indexIsCurrent(db, [a, c]), false);
    assert.equal(indexIsCurrent(db, [{ ...a, hash: 'changed' }, b]), false);
    assert.deepEqual([...indexRows(db, 'src')].map(row => row.path), [a.path]);
    assert.deepEqual([...indexRows(db, a.path)].map(row => row.path), [a.path]);
    assert.deepEqual([...indexRows(db, 'src/missing')], []);

    inputs.length = 0;
    assert.deepEqual(await updateIndex(db, [a, c], embed), { indexed: 1, unchanged: 1, removed: 1, chunks: 2 });
    assert.equal(inputs.length, 1);
    assert.match(inputs[0], /Three/);
    assert.equal([...indexRows(db, b.path)].length, 0);
    await assert.rejects(updateIndex(db, [{ ...a, hash: 'new' }], async () => {
      throw new Error('inference failed');
    }), /inference failed/);
    assert.equal([...indexRows(db, '')].length, 2);
  } finally {
    db.close();
  }
});
