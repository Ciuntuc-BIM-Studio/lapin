/**
 * Working together (docs/plan-multiplayer.md). The host shares the open
 * project from the desktop app (its engine connects out to a relay); a guest
 * joins with the invitation, from the desktop app or the browser, as a thin
 * client: this interface talks to the host's engine instead of a local one,
 * through the relay, every frame sealed with a key drawn from the
 * invitation's secret (the relay never has it). Presence — who is in, where
 * each looks, what each has selected — goes round beside the model.
 *
 * The crypto mirrors the engine's ShareCrypto: HKDF-SHA256 over the secret,
 * salted with the room, the guest's salt and the host's salt (each fresh for
 * the connection, so a relay cannot play a recorded connection to the host
 * again), gives an AES-256-GCM key; a frame is [direction 4][count 8]
 * [ciphertext + tag], its plaintext [kind 1][body] (1: JSON text, 2: an
 * engine frame).
 */

import { create } from 'zustand';
import type { EngineLink, EngineTransport } from './client';
import { notify } from '../app/store';

export const PROTOCOL = 2;
export const DEFAULT_RELAY = 'wss://lapin.ciuntucbimstudio.ro/relay';
/** The port a host sharing on its local network tries first (the engine's LanRelay.DefaultPort; the next free when taken). */
export const LAN_PORT = 47830;

export interface Participant {
  id: string; name: string; color: string; role: 'owner' | 'editor' | 'viewer'; host: boolean;
  presence: Presence;
}
export interface Presence { view?: string; storeyId?: string | null; planViewId?: string | null; cursor?: [number, number] | null; selection?: string[] }
export interface LanAddress { address: string; interface: string; invitation: string }
export interface ShareStatus {
  active: boolean; code: string | null; link: string | null; role: 'editor' | 'viewer'; host: string; relay: string | null; guests: Participant[];
  /** Through a relay (Lapin's or one's own), or on this local network (this computer's own relay, decision 1115). */
  mode?: 'relay' | 'lan';
  /** On the local network: the port, and each address of this computer with the invitation that names it. */
  lan?: { port: number; addresses: LanAddress[] } | null;
}
export interface Welcome { id: string; name: string; color: string; role: 'editor' | 'viewer'; token: string; host: string; app: string; product: string; modules: string[] }

interface ShareState {
  /** The participants now (the host first), while the project is shared or joined. */
  participants: Participant[];
  /** The host's own sharing, as its engine last said. */
  status: ShareStatus | null;
  /** A guest's welcome: who they are in the host's session. */
  welcome: Welcome | null;
  /** Why a guest's session ended (the host stopped, asked them to leave, another version). */
  ended: string | null;
}

export const useShare = create<ShareState>(() => ({ participants: [], status: null, welcome: null, ended: null }));

// ------------------------------------------------------------ the invitation

export interface Invitation { room: string; secret: Uint8Array; relay: string; code: string }

const b64url = (b: Uint8Array) => btoa(String.fromCharCode(...b)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
const unb64url = (s: string) => Uint8Array.from(atob(s.replace(/-/g, '+').replace(/_/g, '/') + '='.repeat((4 - (s.length % 4)) % 4)), (c) => c.charCodeAt(0));

/** An invitation from a link (…#join=<code>) or its code alone; null when it is neither. */
export function parseInvitation(text: string): Invitation | null {
  const code = (text.match(/[#&?]join=([^&\s]+)/)?.[1] ?? text).trim();
  const [room, secret, relay] = code.split('.');
  if (!room || !/^[a-z0-9]{8,32}$/i.test(room) || !secret) return null;
  try {
    const key = unb64url(secret);
    if (key.length < 16) return null;
    return { room, secret: key, relay: relay ? new TextDecoder().decode(unb64url(relay)) : DEFAULT_RELAY, code };
  } catch { return null; }
}

/**
 * A host on the local network: its address with or without the port ("192.168.0.31:47830", "192.168.0.31",
 * "office-pc.local:47831", "ws://…/relay"), as its relay's address; null when it is not one.
 */
export function lanRelay(address: string): string | null {
  const a = address.trim().replace(/^ws:\/\//i, '').replace(/\/relay\/?$/i, '').replace(/\/$/, '');
  const m = a.match(/^(\[[0-9a-f:]+\]|[a-z0-9]([a-z0-9.-]*[a-z0-9])?)(?::(\d{1,5}))?$/i);
  if (!m) return null;
  const port = m[3] ? Number(m[3]) : LAN_PORT;
  if (port < 1 || port > 65535) return null;
  return `ws://${m[1]!.toLowerCase()}:${port}/relay`;
}

/**
 * What Join session… was given: a link or a code (through its relay), or a host's address on the local network and the
 * code ("192.168.0.31:47830" and "abc….xyz", in two fields or in one, separated by a space).
 */
export function parseJoin(text: string, address = ''): Invitation | null {
  let code = text.trim();
  let where = address.trim();
  if (!where) {
    const parts = code.split(/\s+/);
    if (parts.length === 2) {
      // Either order: the one with a dot and no colon is the code.
      const [a, b] = parts as [string, string];
      const isCode = (x: string) => /^[a-z0-9]{8,32}\.[A-Za-z0-9_-]{16,}/i.test(x);
      if (isCode(b) && !isCode(a)) { where = a; code = b; } else if (isCode(a) && !isCode(b)) { where = b; code = a; }
    }
  }
  const inv = parseInvitation(code);
  if (!inv || !where) return inv;
  const relay = lanRelay(where);
  if (!relay) return null;
  const [room, secret] = inv.code.split('.');
  return { ...inv, relay, code: `${room}.${secret}.${b64url(new TextEncoder().encode(relay))}` };
}

const joinUrl = (inv: Invitation) => `${inv.relay.replace(/\/$/, '')}/join?room=${inv.room}`;
const proxied = (inv: Invitation, desktop = isTauri()) => desktop && /^ws:/i.test(inv.relay);
const isTauri = () => typeof window !== 'undefined' && !!(window as unknown as { __TAURI_INTERNALS__?: unknown }).__TAURI_INTERNALS__;

/**
 * Whether this window cannot reach the invitation's relay itself: a page served over https (Lapin's website) may not
 * open a ws:// address (mixed content). The desktop app goes through its own engine instead (relayUrlFor).
 */
export function blockedHere(inv: Invitation, protocol = typeof location !== 'undefined' ? location.protocol : 'http:', desktop = isTauri()): boolean {
  return !desktop && protocol === 'https:' && /^ws:/i.test(inv.relay);
}

/** Why a browser on https cannot join a session on the local network, and what to do. */
export const BLOCKED_HERE = 'This session is shared on a local network: join it from the Lapin desktop app (File → Join session…). A browser on Lapin\'s website cannot reach an address on the local network.';

/**
 * Where this window opens the connection to the relay: the relay's join itself, or, in the desktop app for a ws://
 * relay (a host on the local network), this computer's engine, which carries the frames there still sealed (the app's
 * windows may only talk to this computer).
 */
export async function relayUrlFor(inv: Invitation, desktop = isTauri(), localEngine?: () => Promise<string>): Promise<string> {
  const join = joinUrl(inv);
  if (!proxied(inv, desktop)) return join;
  const engineWs = await (localEngine ?? (async () => (await import('./client')).engineUrl()))();
  // The engine's address without its path and its window token (decision 4800): the proxy needs neither.
  return `${engineWs.replace(/\/ws(\?.*)?$/, '')}/relay-proxy?to=${encodeURIComponent(join)}`;
}

const JOIN_KEY = 'lapin.join';
const NAME_KEY = 'lapin.name';

/** The invitation this window joins with: from its address (the link opened), else from a join made before a reload. */
export function currentInvitation(): Invitation | null {
  const fromUrl = typeof location !== 'undefined' ? parseInvitation(location.hash) : null;
  if (fromUrl) { try { sessionStorage.setItem(JOIN_KEY, fromUrl.code); } catch { /* this window only */ } return fromUrl; }
  try { const kept = sessionStorage.getItem(JOIN_KEY); return kept ? parseInvitation(kept) : null; } catch { return null; }
}

export const isGuest = (): boolean => joined !== null;
const joined = currentInvitation();
export const invitation = (): Invitation | null => joined;

export function savedName(): string {
  try { return localStorage.getItem(NAME_KEY) ?? ''; } catch { return ''; }
}
export function saveName(name: string): void {
  try { localStorage.setItem(NAME_KEY, name.trim()); } catch { /* not kept */ }
}

/** Join with an invitation: this window becomes the host's guest (it reloads into their session). */
export function join(inv: Invitation, name: string): void {
  saveName(name);
  try { sessionStorage.setItem(JOIN_KEY, inv.code); } catch { /* kept in the address */ }
  location.hash = `join=${inv.code}`;
  location.reload();
}

/** Leave the host's session: back to this computer's own engine. */
export function leave(): void {
  try { sessionStorage.removeItem(JOIN_KEY); sessionStorage.removeItem(`lapin.token.${joined?.room}`); } catch { /* gone with the window */ }
  history.replaceState(null, '', location.pathname + location.search);
  location.reload();
}

// ------------------------------------------------------------ the crypto

async function connectionKey(inv: Invitation, guestSalt: Uint8Array, hostSalt: Uint8Array): Promise<CryptoKey> {
  const base = await crypto.subtle.importKey('raw', inv.secret as BufferSource, 'HKDF', false, ['deriveKey']);
  const room = new TextEncoder().encode(inv.room);
  const s = new Uint8Array(room.length + guestSalt.length + hostSalt.length);
  s.set(room); s.set(guestSalt, room.length); s.set(hostSalt, room.length + guestSalt.length);
  return crypto.subtle.deriveKey({ name: 'HKDF', hash: 'SHA-256', salt: s, info: new TextEncoder().encode('lapin-share-v2') }, base, { name: 'AES-GCM', length: 256 }, false, ['encrypt', 'decrypt']);
}

/** One connection's sealing and opening, as a guest: out on direction 0, in on 1, counts rising. */
export class GuestCrypto {
  private sent = 0n;
  private received = 0n;
  constructor(private readonly key: CryptoKey) {}

  static async create(inv: Invitation, guestSalt: Uint8Array, hostSalt: Uint8Array): Promise<GuestCrypto> {
    if (guestSalt.length !== 16 || hostSalt.length !== 16) throw new Error('A salt is 16 bytes.');
    return new GuestCrypto(await connectionKey(inv, guestSalt, hostSalt));
  }

  async seal(kind: number, body: Uint8Array): Promise<Uint8Array> {
    const nonce = new Uint8Array(12);
    const v = new DataView(nonce.buffer);
    v.setUint32(0, 0);
    v.setBigUint64(4, ++this.sent);
    const plain = new Uint8Array(1 + body.length);
    plain[0] = kind; plain.set(body, 1);
    const sealed = new Uint8Array(await crypto.subtle.encrypt({ name: 'AES-GCM', iv: nonce }, this.key, plain));
    const frame = new Uint8Array(12 + sealed.length);
    frame.set(nonce); frame.set(sealed, 12);
    return frame;
  }

  async open(frame: Uint8Array): Promise<Uint8Array | null> {
    if (frame.length < 12 + 16 + 1) return null;
    const v = new DataView(frame.buffer, frame.byteOffset, 12);
    if (v.getUint32(0) !== 1) return null;
    const count = v.getBigUint64(4);
    if (count <= this.received) return null;
    try {
      const plain = new Uint8Array(await crypto.subtle.decrypt({ name: 'AES-GCM', iv: frame.slice(0, 12) }, this.key, frame.slice(12)));
      this.received = count;
      return plain;
    } catch { return null; }
  }
}

// ------------------------------------------------------------ the guest's transport

/**
 * The host's engine through the relay, as a guest: in the clear, the
 * protocol and this connection's salt ([0][protocol][salt 16]), answered with
 * the host's salt ([0][salt 16]) or, from a host of another protocol,
 * [1][its protocol]; then, sealed with the key of both salts, hello (name,
 * protocol, the token of an earlier connection so one comes back as the same
 * participant), the welcome, then the engine protocol as with a local engine.
 * Frames are opened in order (decryption is asynchronous; a queue keeps them
 * as they came), and sent in order on a chain of their own; a frame that
 * fails on either is reported and the next goes on.
 */
export function relayTransport(inv: Invitation, name: () => string): EngineTransport {
  let fatal = false;
  // Once in: how many times in a row the session could not be reached again (the host gone without a word).
  let welcomedOnce = false;
  let misses = 0;
  return {
    get retries() { return !fatal; },
    connect: ({ onOpen, onMessage, onClose }) => {
      if (blockedHere(inv)) { fatal = true; useShare.setState({ ended: BLOCKED_HERE }); return Promise.reject(new Error(BLOCKED_HERE)); }
      // Straight to the relay at once; through this computer's engine once its address is known.
      return proxied(inv) ? relayUrlFor(inv).then(start) : start(joinUrl(inv));
      function start(url: string) {
      return new Promise<void>((resolve, reject) => {
      const ws = new WebSocket(url);
      ws.binaryType = 'arraybuffer';
      const salt = crypto.getRandomValues(new Uint8Array(16));
      let box: GuestCrypto | null = null;
      let welcomed = false;
      let hostSalted = false;
      let queue = Promise.resolve();
      let sending = Promise.resolve();
      /** Each step on a chain of its own catches its own failure: one bad frame never stops the frames after it. */
      const step = (chain: Promise<void>, work: () => Promise<void>, what: string) => chain.then(work).catch((e: unknown) => {
        const why = e instanceof Error ? e.message : String(e);
        console.error(`[share] ${what}: ${why}`);
        // Before the welcome the join itself failed: the connection let go (connect settles); after it, the user told.
        if (!welcomed) fail(`${what} ${why}`); else notify(what);
      });
      const tokenKey = `lapin.token.${inv.room}`;
      const fail = (why: string, final = false) => {
        if (final) { fatal = true; useShare.setState({ ended: why }); }
        if (!welcomed && welcomedOnce && !final && ++misses >= 8) {
          fatal = true;
          useShare.setState({ ended: 'The session closed: the host stopped sharing, quit Lapin or lost the connection.' });
        }
        if (!welcomed) reject(new Error(why));
        try { ws.close(); } catch { /* closed */ }
      };
      const sendText = async (text: string) => { if (box && ws.readyState === WebSocket.OPEN) ws.send(await box.seal(1, new TextEncoder().encode(text))); };
      ws.onopen = () => {
        try { ws.send(new Uint8Array([0, PROTOCOL, ...salt])); } catch (e) { fail(`The session could not be reached: ${e instanceof Error ? e.message : String(e)}`); }
      };
      /** The host's salt, in the clear: the key of both, then hello. */
      const greet = async (data: Uint8Array) => {
        if (data.length === 2 && data[0] === 1) { fail(`The host runs another version of Lapin: update Lapin (Help → Check for updates) and join again.`, true); return; }
        if (data.length !== 17 || data[0] !== 0) { fail('The session answered something else: the link may be wrong.'); return; }
        try {
          box = await GuestCrypto.create(inv, salt, data.slice(1));
          hostSalted = true;
          let token: string | null = null;
          try { token = sessionStorage.getItem(tokenKey); } catch { /* new each time */ }
          await sendText(JSON.stringify({ hello: { name: name() || 'Guest', protocol: PROTOCOL, token } }));
        } catch (e) {
          fail(`The session could not be joined: ${e instanceof Error ? e.message : String(e)}`);
        }
      };
      ws.onmessage = (ev) => {
        const data = new Uint8Array(ev.data as ArrayBuffer);
        queue = step(queue, async () => {
          if (!hostSalted) { await greet(data); return; }
          const plain = box ? await box.open(data) : null;
          if (!plain) { fail('A frame from the session did not open: the link may be wrong.'); return; }
          if (plain[0] === 2) { onMessage(plain.slice(1).buffer); return; }
          const text = new TextDecoder().decode(plain.slice(1));
          if (!welcomed) {
            const msg = JSON.parse(text) as { welcome?: Welcome; refused?: string };
            if (msg.refused) { fail(msg.refused, true); return; }
            if (!msg.welcome) return;
            welcomed = true;
            welcomedOnce = true;
            misses = 0;
            try { sessionStorage.setItem(tokenKey, msg.welcome.token); } catch { /* a new participant next time */ }
            useShare.setState({ welcome: msg.welcome, ended: null });
            const link: EngineLink = { send: (t) => void (sending = step(sending, () => sendText(t), 'A call to the session could not be sent.')), close: () => ws.close() };
            onOpen(link);
            resolve();
            return;
          }
          const ended = text.startsWith('{"event":"ended"') ? (JSON.parse(text) as { data: string }).data : null;
          if (ended) { fatal = true; useShare.setState({ ended }); }
          onMessage(text);
        }, 'A frame from the session could not be read; the session goes on.');
      };
      ws.onerror = () => { if (!welcomed) fail('The session could not be reached: the host may have stopped sharing.'); };
      ws.onclose = () => {
        if (!welcomed) { fail(hostSalted ? 'The session is not open: the host may have stopped sharing.' : 'The session is not open: the host may have stopped sharing, or runs another version of Lapin.'); return; }
        onClose();
      };
      });
      }
    },
  };
}

// ------------------------------------------------------------ presence

let last = '';
let timer: ReturnType<typeof setTimeout> | null = null;
let pending: Presence = {};
let sender: ((p: Presence) => void) | null = null;

/** Where presence goes (the engine client, once connected). */
export function setPresenceSender(send: (p: Presence) => void): void { sender = send; }

/** What this participant shows the others, merged and sent at most ten times a second, only while others are there. */
export function reportPresence(p: Presence): void {
  pending = { ...pending, ...p };
  if (timer || !sender) return;
  timer = setTimeout(() => {
    timer = null;
    const others = useShare.getState().participants.length > 1;
    const text = JSON.stringify(pending);
    if (!others || text === last) return;
    last = text;
    sender?.(pending);
  }, 100);
}

/** The others (not this window's participant), for drawing their cursors and selections. */
export function others(list: Participant[], welcome: Welcome | null): Participant[] {
  const me = welcome?.id ?? 'me';
  return list.filter((p) => p.id !== me);
}
