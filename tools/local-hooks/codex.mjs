import { readFileSync } from 'node:fs';
import { dirname, relative, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { checkEdit, hotfixPaths, isInside, repo, resolvedTarget } from './policy.mjs';

const mutators = /(?:^|[;|\n&{}])\s*(?:\x26\s+)?(Set-Content|Add-Content|Clear-Content|Out-File|New-Item|Remove-Item|Move-Item|Copy-Item|Rename-Item|tee(?:-object)?|rm|mv|cp|touch|mkdir|rmdir|del|ren|ni|sc|ac|ri|mi|ci|cpi|rni|saps)\b([^\n;|]*)/gi;
const value = /^(?:"([^"$\x60]+)"|'([^']+)'|([^\s"'$():;&|<>]+))/;
const optionPath = /(?:^|\s)-(?:LiteralPath|Path|FilePath|PSPath|Destination)\s+/gi;

function literal(text) {
  const match = value.exec(text.trimStart());
  return match && (match[1] ?? match[2] ?? match[3]);
}

export function classify(tool, command) {
  if (tool === 'apply_patch') {
    const targets = [...command.matchAll(/^\*\*\* (?:Add File|Update File|Delete File|Move to): (.+)\r?$/gm)]
      .map(match => match[1].trim());
    return targets.length ? targets : [null];
  }

  const wrapper = /^(?:\s*\x26\s*)?(?:"[^"]*(?:pwsh|powershell)(?:\.exe)?"|[^\s"]*(?:pwsh|powershell)(?:\.exe)?)(?=\s|$)[^\r\n]*?\s-(?:Command|c)\s+/i.exec(command);
  const statement = wrapper ? command.slice(wrapper[0].length).replace(/^(['"])([\s\S]*)\1$/, '$2') : command;
  // Here-string contents are data for simple shell commands. Common file APIs are checked separately.
  const shell = statement.replace(/@(['"])\r?\n[\s\S]*?^\1@/gm, '""');
  const targets = [];
  for (const [, name, args] of shell.matchAll(mutators)) {
    const paths = [...args.matchAll(optionPath)].map(match => literal(args.slice(match.index + match[0].length)));
    const singleTarget = /^(?:Set-Content|Add-Content|Clear-Content|Out-File|New-Item|Remove-Item|touch|mkdir|rmdir|rm|del|ni|sc|ac|ri)$/i.test(name);
    if (!singleTarget) targets.push(null);
    else if (paths.length) targets.push(...paths);
    else targets.push(args.trimStart().startsWith('-') ? null : literal(args));
    if (paths.length && /,/.test(args)) targets.push(null);
  }
  if (/(?:^|[^<>=])>{1,2}\s*(?![>&])/.test(shell) ||
      /::\s*(?:Write(?:All|Lines)|Append|Create|Copy|Delete|Move|Replace|OpenWrite|SetAttributes)|\.(?:write_text|write_bytes|unlink|rename|replace|mkdir|rmdir)\s*\(|\b(?:writeFile(?:Sync)?|appendFile(?:Sync)?|mkdirSync|renameSync|unlinkSync|rmSync|copyFile|shutil\.(?:copy|move|rmtree)|Remove-ItemProperty|Set-Item|Invoke-WebRequest\b[^\n;]*-OutFile)\b/i.test(command) ||
      /\bopen\s*\([^\n]+,\s*['"][wax]/i.test(command)) {
    targets.push(null);
  }
  return targets;
}

function isOpenSpecArtifact(path) {
  return /^openspec\/(?:changes|specs)(?:\/|$)/.test(path);
}

export function evaluate(event, installedCommon) {
  const cwd = event.tool_input?.workdir ?? event.cwd;
  if (typeof cwd !== 'string') return;
  let state;
  try {
    state = repo(cwd);
  } catch {
    return;
  }
  if (state.common !== installedCommon) return;
  const command = event.tool_input?.command ?? event.tool_input?.patch;
  const input = Array.isArray(command) ? command.join(' ') : command;
  if (typeof input !== 'string') return;
  const targets = classify(event.tool_name, input);
  if (!targets.length) return;

  const paths = [];
  for (const target of targets) {
    const physical = resolvedTarget(cwd, target);
    if (!physical) {
      paths.push(null);
      continue;
    }
    if (isInside(state.root, physical)) {
      paths.push(relative(state.root, physical).split(sep).join('/'));
      continue;
    }
    try {
      if (repo(dirname(physical)).common === state.common) {
        throw new Error('Выполните правку в сессии рабочего дерева, которому принадлежит файл.');
      }
    } catch (error) {
      if (error.message.startsWith('Выполните правку')) throw error;
      // Temp output outside Pelican is outside this hook's scope.
    }
  }
  if (!paths.length || paths.every(path => path && isOpenSpecArtifact(path))) return;
  const conflicts = hotfixPaths(state, true);
  if (conflicts && paths.every(path => path && conflicts.has(path))) return;
  checkEdit(state);
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  try {
    const event = JSON.parse(readFileSync(0, 'utf8'));
    evaluate(event, dirname(dirname(dirname(fileURLToPath(import.meta.url)))));
  } catch (error) {
    console.log(JSON.stringify({ hookSpecificOutput: {
      hookEventName: 'PreToolUse',
      permissionDecision: 'deny',
      permissionDecisionReason: error.message,
    } }));
  }
}
