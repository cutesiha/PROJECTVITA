// 디스코드 서버의 대화를 마크다운 파일로 받아 온다 (기획 채팅 정리용).
// 쓰는 법: node Tools/discord_dump.mjs [저장 폴더] [며칠 전까지 (비우면 전부)]
//   예) node Tools/discord_dump.mjs "C:/Users/USER/Documents/VITA_디코기록" 30
// 봇 토큰은 레포에 두지 않는다. %USERPROFILE%/.claude/channels/discord/.env 의 DISCORD_BOT_TOKEN을 읽는다.
// 봇이 들어가 있는 서버의 모든 글 채널, 공지 채널, 스레드(진행 중 + 보관된 공개 스레드)를 받는다.
// 첨부 이미지는 채널 폴더 안 files/ 에 내려받는다. 이미 받은 파일은 건너뛴다.
// 봇에게 필요한 것: Message Content Intent(개발자 포털), 채널 보기 + 메시지 기록 보기 권한.

import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';

const API = 'https://discord.com/api/v10';
const outDir = process.argv[2] || path.join(os.homedir(), 'Documents', 'VITA_디코기록');
const days = Number(process.argv[3] || 0);
const since = days > 0 ? Date.now() - days * 86400000 : 0;

function readToken() {
  if (process.env.DISCORD_BOT_TOKEN) return process.env.DISCORD_BOT_TOKEN.trim();
  const file = path.join(os.homedir(), '.claude', 'channels', 'discord', '.env');
  const m = fs.readFileSync(file, 'utf8').match(/DISCORD_BOT_TOKEN=(.+)/);
  if (!m) throw new Error(`${file}에 DISCORD_BOT_TOKEN이 없다`);
  return m[1].trim();
}
const token = readToken();

async function api(route) {
  for (;;) {
    const res = await fetch(API + route, { headers: { Authorization: `Bot ${token}` } });
    if (res.status === 429) {
      const body = await res.json();
      await new Promise(r => setTimeout(r, (body.retry_after ?? 1) * 1000 + 100));
      continue;
    }
    if (res.status === 403 || res.status === 404) return null; // 권한 없는 채널
    if (!res.ok) throw new Error(`${route}: ${res.status} ${await res.text()}`);
    return res.json();
  }
}

const safe = s => s.replace(/[\\/:*?"<>|]/g, '_').trim() || '_';
const kst = iso => new Date(new Date(iso).getTime() + 9 * 3600000).toISOString().replace('T', ' ').slice(0, 16);

async function download(url, file) {
  if (fs.existsSync(file)) return;
  const res = await fetch(url);
  if (!res.ok) return;
  fs.writeFileSync(file, Buffer.from(await res.arrayBuffer()));
}

/** 채널 하나의 메시지를 전부 (오래된 것부터) */
async function fetchAll(channelId) {
  const all = [];
  let before = '';
  for (;;) {
    const batch = await api(`/channels/${channelId}/messages?limit=100${before ? `&before=${before}` : ''}`);
    if (!batch || batch.length === 0) break;
    all.push(...batch);
    before = batch[batch.length - 1].id;
    if (since && new Date(batch[batch.length - 1].timestamp).getTime() < since) break;
    if (batch.length < 100) break;
  }
  return all.filter(m => !since || new Date(m.timestamp).getTime() >= since).reverse();
}

async function dumpChannel(guildDir, name, channelId) {
  const msgs = await fetchAll(channelId);
  if (msgs.length === 0) return 0;
  const dir = path.join(guildDir, safe(name));
  const filesDir = path.join(dir, 'files');
  fs.mkdirSync(filesDir, { recursive: true });
  const lines = [`# ${name}`, '', `받은 날: ${kst(new Date().toISOString())} (한국 시간), 메시지 ${msgs.length}개`, ''];
  for (const m of msgs) {
    const who = m.member?.nick || m.author.global_name || m.author.username;
    lines.push(`**${who}** — ${kst(m.timestamp)}`);
    if (m.content) lines.push(m.content);
    for (const a of m.attachments || []) {
      const file = `${m.id}_${safe(a.filename)}`;
      await download(a.url, path.join(filesDir, file));
      const isImage = (a.content_type || '').startsWith('image/');
      lines.push(isImage ? `![${a.filename}](files/${encodeURI(file)})` : `[첨부: ${a.filename}](files/${encodeURI(file)})`);
    }
    for (const e of m.embeds || []) if (e.title || e.description) lines.push(`> ${e.title ?? ''} ${e.description ?? ''}`.trim());
    lines.push('');
  }
  fs.writeFileSync(path.join(dir, 'messages.md'), lines.join('\n'), 'utf8');
  return msgs.length;
}

const guilds = await api('/users/@me/guilds');
if (!guilds || guilds.length === 0) throw new Error('봇이 들어가 있는 서버가 없다');
for (const g of guilds) {
  const guildDir = path.join(outDir, safe(g.name));
  fs.mkdirSync(guildDir, { recursive: true });
  const channels = (await api(`/guilds/${g.id}/channels`)) || [];
  const categories = Object.fromEntries(channels.filter(c => c.type === 4).map(c => [c.id, c.name]));
  const textLike = channels.filter(c => c.type === 0 || c.type === 5).sort((a, b) => a.position - b.position);
  const summary = [];
  for (const c of textLike) {
    const label = (categories[c.parent_id] ? `${categories[c.parent_id]} - ` : '') + c.name;
    const n = await dumpChannel(guildDir, label, c.id);
    summary.push(`${label}: ${n === 0 ? '없음 또는 권한 없음' : n + '개'}`);
    // 보관된 공개 스레드
    const archived = await api(`/channels/${c.id}/threads/archived/public?limit=100`);
    for (const t of archived?.threads || []) {
      const tn = await dumpChannel(guildDir, `${label} - 스레드 ${t.name}`, t.id);
      if (tn) summary.push(`  스레드 ${t.name}: ${tn}개`);
    }
  }
  // 진행 중인 스레드와 포럼 글
  const active = await api(`/guilds/${g.id}/threads/active`);
  for (const t of active?.threads || []) {
    const parent = channels.find(c => c.id === t.parent_id);
    const tn = await dumpChannel(guildDir, `${parent ? parent.name + ' - ' : ''}스레드 ${t.name}`, t.id);
    if (tn) summary.push(`  스레드 ${t.name}: ${tn}개`);
  }
  console.log(`== ${g.name}\n` + summary.join('\n'));
}
console.log(`저장 위치: ${outDir}`);
