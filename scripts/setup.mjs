#!/usr/bin/env node
// Workspace setup for AI Usage Bar (orca.yaml scripts.setup).
//
// Runs the same on Windows, macOS and Linux:
//   1. find a .NET SDK (PATH, then ~/.dotnet); on Linux/macOS install the
//      .NET 8 SDK into ~/.dotnet with Microsoft's dotnet-install.sh if none is found
//      (no sudo), and link it into ~/.local/bin so later shells find it;
//   2. dotnet restore + dotnet build of AIUsageBar.sln.
//
// The app targets .NET Framework 4.8 + WinForms, so off Windows it compiles
// with EnableWindowsTargeting but cannot run the app or the xunit tests.
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, rmSync, symlinkSync, writeFileSync, lstatSync } from 'node:fs';
import { homedir, tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const repoRoot = join(dirname(fileURLToPath(import.meta.url)), '..');
const isWindows = process.platform === 'win32';
const log = (msg) => console.log(`[setup] ${msg}`);
const fail = (msg) => {
  console.error(`[setup] error: ${msg}`);
  process.exit(1);
};
const run = (cmd, args, opts = {}) => {
  log(`$ ${cmd} ${args.join(' ')}`);
  const r = spawnSync(cmd, args, { stdio: 'inherit', cwd: repoRoot, ...opts });
  if (r.error) fail(`${cmd} could not start: ${r.error.message}`);
  if (r.status !== 0) fail(`${cmd} ${args[0]} exited with ${r.status}`);
};
const hasSdk = (dotnet) => {
  const r = spawnSync(dotnet, ['--list-sdks'], { encoding: 'utf8' });
  return !r.error && r.status === 0 && r.stdout.trim().length > 0;
};

const userDotnetDir = join(homedir(), '.dotnet');
const userDotnet = join(userDotnetDir, isWindows ? 'dotnet.exe' : 'dotnet');
let dotnet = hasSdk('dotnet') ? 'dotnet' : existsSync(userDotnet) && hasSdk(userDotnet) ? userDotnet : '';

if (!dotnet) {
  if (isWindows) fail('no .NET SDK found. Install it with:  winget install Microsoft.DotNet.SDK.8');
  log('no .NET SDK found; installing .NET 8 SDK into ~/.dotnet');
  const tmp = mkdtempSync(join(tmpdir(), 'dotnet-install-'));
  try {
    const script = join(tmp, 'dotnet-install.sh');
    const res = await fetch('https://dot.net/v1/dotnet-install.sh');
    if (!res.ok) fail(`downloading dotnet-install.sh failed: HTTP ${res.status}`);
    writeFileSync(script, Buffer.from(await res.arrayBuffer()));
    run('bash', [script, '--channel', '8.0', '--install-dir', userDotnetDir, '--no-path']);
  } finally {
    rmSync(tmp, { recursive: true, force: true });
  }
  if (!hasSdk(userDotnet)) fail(`the SDK in ${userDotnetDir} does not run`);
  dotnet = userDotnet;
}

// Make a user-installed SDK visible to later shells (agents, env doctor).
if (dotnet === userDotnet && !isWindows) {
  const binDir = join(homedir(), '.local', 'bin');
  const link = join(binDir, 'dotnet');
  mkdirSync(binDir, { recursive: true });
  let present = false;
  try {
    lstatSync(link);
    present = true;
  } catch {}
  if (!present) {
    symlinkSync(userDotnet, link);
    log(`linked ${link} -> ${userDotnet}`);
  }
}

const env = { ...process.env, DOTNET_CLI_TELEMETRY_OPTOUT: '1', DOTNET_NOLOGO: '1' };
if (dotnet === userDotnet) env.DOTNET_ROOT = userDotnetDir;
const winTargeting = isWindows ? [] : ['-p:EnableWindowsTargeting=true'];

run(dotnet, ['restore', 'AIUsageBar.sln', ...winTargeting], { env });
run(dotnet, ['build', 'AIUsageBar.sln', '--no-restore', '--nologo', ...winTargeting], { env });
log(isWindows ? 'done. Run tests with: dotnet test' : 'done (build only: the net48 WinForms app and its tests need Windows to run)');
