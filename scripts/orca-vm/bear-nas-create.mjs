#!/usr/bin/env node
// Orca per-workspace environment recipe "bear-nas" (SSH mode).
//
// Readies the primary checkout on the persistent bear-nas host and prints the
// SSH connection block Orca dials. No `orca serve`, no pairing code, no secrets:
// the repo is public, so the clone is anonymous HTTPS, and the SSH key stays on
// this desktop (its path comes from your own ~/.ssh/config via `ssh -G`).
//
// stdout carries exactly one JSON object. Everything else goes to stderr.
//
// Values resolve env -> state file -> fallback:
//   AIUSAGEBAR_ENV_SSH_HOST     ssh alias or host name     (state.sshHost)
//   AIUSAGEBAR_ENV_LABEL        label shown in Orca        (state.label)
//   AIUSAGEBAR_ENV_REPO_URL     repo to clone on the host  (state.repoUrl)
//   AIUSAGEBAR_ENV_REPO_REF     branch to fetch            (state.repoRef)
//   AIUSAGEBAR_ENV_PROJECT_ROOT absolute path on the host  (state.projectRoot)
import { spawnSync } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import { homedir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const log = (msg) => process.stderr.write(`[bear-nas] ${msg}\n`);
const fail = (msg) => {
  log(`error: ${msg}`);
  process.exit(1);
};

let state = {};
const statePath = join(here, 'bear-nas-state.json');
if (existsSync(statePath)) {
  try {
    state = JSON.parse(readFileSync(statePath, 'utf8'));
  } catch (err) {
    fail(`cannot parse ${statePath}: ${err.message}`);
  }
}
const value = (envName, stateKey, fallback = '') => {
  const fromEnv = process.env[envName];
  if (fromEnv && fromEnv.trim()) return fromEnv.trim();
  const fromState = state[stateKey];
  if (typeof fromState === 'string' && fromState.trim()) return fromState.trim();
  return fallback;
};

const sshHost = value('AIUSAGEBAR_ENV_SSH_HOST', 'sshHost', 'bear-nas');
const label = value('AIUSAGEBAR_ENV_LABEL', 'label', sshHost);
const repoUrl = value('AIUSAGEBAR_ENV_REPO_URL', 'repoUrl');
const repoRef = value('AIUSAGEBAR_ENV_REPO_REF', 'repoRef', 'main');
const projectRoot = value('AIUSAGEBAR_ENV_PROJECT_ROOT', 'projectRoot');

if (!repoUrl) fail('repoUrl is not set (state file or AIUSAGEBAR_ENV_REPO_URL)');
if (!projectRoot.startsWith('/')) fail(`projectRoot must be an absolute path on the host, got "${projectRoot}"`);
if (!/^[A-Za-z0-9._\/-]+$/.test(repoRef)) fail(`repoRef has unexpected characters: "${repoRef}"`);

// 1. Resolve the effective SSH settings for the alias from this desktop's own config.
const g = spawnSync('ssh', ['-G', sshHost], { encoding: 'utf8' });
if (g.error) fail(`ssh is not available on PATH: ${g.error.message}`);
if (g.status !== 0) fail(`ssh -G ${sshHost} failed: ${(g.stderr || '').trim()}`);
const cfg = { identityfile: [] };
for (const line of g.stdout.split(/\r?\n/)) {
  const m = line.match(/^(\S+)\s+(.*)$/);
  if (!m) continue;
  const key = m[1].toLowerCase();
  if (key === 'identityfile') cfg.identityfile.push(m[2]);
  else if (!(key in cfg)) cfg[key] = m[2];
}
const expandHome = (p) => (p.startsWith('~') ? join(homedir(), p.slice(1)) : p);
const host = cfg.hostname;
const port = Number(cfg.port || 22);
const username = cfg.user;
const identityFile = cfg.identityfile.map(expandHome).find((p) => existsSync(p)) || '';
const identitiesOnly = (cfg.identitiesonly || '').toLowerCase() === 'yes';
const jumpHost = cfg.proxyjump && cfg.proxyjump !== 'none' ? cfg.proxyjump : '';
const proxyCommand = cfg.proxycommand && cfg.proxycommand !== 'none' ? cfg.proxycommand : '';
if (!host || !username || !Number.isInteger(port)) fail(`could not resolve host/user/port for "${sshHost}" from ssh -G`);
if (jumpHost && proxyCommand) fail('ssh config sets both ProxyJump and ProxyCommand; Orca needs exactly one');
log(`target ${username}@${host}:${port}${identityFile ? ' (key from ssh config)' : ''}`);

// 2. Ready the primary checkout on the host. Orca creates each workspace's
//    linked worktree from it, so this never resets or deletes anything.
const q = (s) => `'${String(s).replace(/'/g, `'\\''`)}'`;
const remoteSync = `set -euo pipefail
export GIT_TERMINAL_PROMPT=0
root=${q(projectRoot)}; url=${q(repoUrl)}; ref=${q(repoRef)}
if [ ! -d "$root/.git" ]; then
  mkdir -p "$(dirname "$root")"
  echo "cloning $url into $root" >&2
  git clone --branch "$ref" "$url" "$root" >&2
else
  cd "$root"
  git fetch --quiet origin "$ref" >&2
  branch="$(git symbolic-ref --quiet --short HEAD || true)"
  if [ "$branch" = "$ref" ] && [ -z "$(git status --porcelain --untracked-files=no)" ]; then
    git merge --ff-only --quiet FETCH_HEAD >&2 || echo "warning: $ref could not fast-forward; left as is" >&2
  else
    echo "warning: primary checkout is on '\${branch:-detached}' or has local changes; left as is" >&2
  fi
fi
cd "$root"
echo "primary checkout at $(git rev-parse --short HEAD) on $(git symbolic-ref --quiet --short HEAD || echo detached)" >&2`;

const sshArgs = ['-o', 'BatchMode=yes', '-o', 'StrictHostKeyChecking=yes', '-o', 'ConnectTimeout=15', sshHost, `bash -lc ${q(remoteSync)}`];
const r = spawnSync('ssh', sshArgs, { stdio: ['ignore', 'pipe', 'inherit'], encoding: 'utf8' });
if (r.stdout) process.stderr.write(r.stdout);
if (r.error) fail(`ssh failed to start: ${r.error.message}`);
if (r.status !== 0) fail(`preparing ${projectRoot} on ${sshHost} failed (ssh exit ${r.status})`);

// 3. The one JSON object Orca reads.
const target = { label, host, port, username };
if (identityFile) target.identityFile = identityFile;
if (identitiesOnly) target.identitiesOnly = true;
if (jumpHost) target.jumpHost = jumpHost;
if (proxyCommand) target.proxyCommand = proxyCommand;
process.stdout.write(`${JSON.stringify({ schemaVersion: 1, connection: { type: 'ssh', projectRoot, target } })}\n`);
