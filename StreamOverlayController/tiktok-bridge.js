const https = require('https');
const connector = require('tiktok-live-connector');

const TikTokClient = connector.TikTokLiveConnection || connector.WebcastPushConnection;
const SignConfig = connector.SignConfig;
const RouteConfig = connector.RouteConfig;
const WebcastEvent = connector.WebcastEvent || {
    CHAT: 'chat',
    GIFT: 'gift',
    FOLLOW: 'follow',
    LIKE: 'like',
    STREAM_END: 'streamEnd'
};
const ControlEvent = connector.ControlEvent || {
    DISCONNECTED: 'disconnected',
    ERROR: 'error'
};

const rawChannel = (process.argv[2] || '').trim().replace(/^@+/, '');
const signApiKey = (process.env.EULERSTREAM_API_KEY || '').trim();
const appLang = (process.env.APP_LANG || 'hu').trim().toLowerCase();

const I18N = {
    hu: {
        missing_user: 'Hiányzó TikTok felhasználónév.',
        missing_key: 'Hiányzó EULERSTREAM_API_KEY! Add meg a Beállítások fülön.',
        connector_fail: 'A tiktok-live-connector nem tölthető be.',
        viewer: 'Néző',
        gift: 'Ajándék',
        stream_ended: 'Az élő adás véget ért. Várakozás a következő adásra...',
        disconnected_retry: 'A kapcsolat megszakadt, újracsatlakozás...',
        connected: (ch, id) => `Sikeresen csatlakozva: @${ch} (Room ID: ${id})`
    },
    en: {
        missing_user: 'Missing TikTok username.',
        missing_key: 'Missing EULERSTREAM_API_KEY! Enter it on the Settings tab.',
        connector_fail: 'Failed to load tiktok-live-connector.',
        viewer: 'Viewer',
        gift: 'Gift',
        stream_ended: 'Live stream ended. Waiting for the next stream...',
        disconnected_retry: 'Connection lost, reconnecting...',
        connected: (ch, id) => `Successfully connected: @${ch} (Room ID: ${id})`
    },
    de: {
        missing_user: 'TikTok-Benutzername fehlt.',
        missing_key: 'EULERSTREAM_API_KEY fehlt! Bitte unter Einstellungen eingeben.',
        connector_fail: 'tiktok-live-connector konnte nicht geladen werden.',
        viewer: 'Zuschauer',
        gift: 'Geschenk',
        stream_ended: 'Livestream beendet. Warte auf den nächsten Stream...',
        disconnected_retry: 'Verbindung unterbrochen, erneutes Verbinden...',
        connected: (ch, id) => `Erfolgreich verbunden: @${ch} (Room ID: ${id})`
    }
};

const L = I18N[appLang] || I18N.hu;

if (SignConfig && signApiKey) SignConfig.apiKey = signApiKey;
if (RouteConfig) {
    RouteConfig.fetchRoomGifts = async () => ({});
    RouteConfig.fetchRoomGiftsFromProvider = async () => ({});
}

function dbg(tag, data) {
    if (process.env.BRIDGE_DEBUG !== '1') return;
    try {
        const payload = typeof data === 'string'
            ? data
            : JSON.stringify(data, (_, v) => (typeof v === 'bigint' ? v.toString() : v));
        process.stderr.write(`[debug:${tag}] ${String(payload).slice(0, 1200)}\n`);
    } catch {}
}

function emit(payload) {
    process.stdout.write(JSON.stringify(payload) + '\n');
}

function emitStatus(state, message = '', roomId = '') {
    dbg('status', { state, roomId, message });
    emit({ type: 'status', state, message, roomId });
}

if (!rawChannel) {
    emit({ type: 'error', message: L.missing_user });
    emitStatus('offline', '');
    process.exit(1);
}
if (!signApiKey) {
    emit({ type: 'error', message: L.missing_key });
    emitStatus('offline', '');
    process.exit(1);
}
if (typeof TikTokClient !== 'function') {
    emit({ type: 'error', message: L.connector_fail });
    emitStatus('offline', '');
    process.exit(1);
}

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));

const SLEEP_POLL_MS = 2000;       // Ennyinként nézi a weboldalt alvó módban
const WEB_TIMEOUT_MS = 4500;      // Rövid timeout, hogy ne ragadjon be kérés
const ONLINE_SETTLE_MS = 700;    // Rövid védelem azonnali streamEnd ellen
const GIFT_STREAK_IDLE_MS = 4000;
const pendingStreaks = new Map();

let activeConnection = null;
let isShuttingDown = false;
let signFailures = 0;

function isSignError(msg) {
    return /sign server|econnreset|econnrefused|etimedout|socket hang up/i.test(String(msg || ''));
}

function getBackoffMs(isSignIssue) {
    if (!isSignIssue) return SLEEP_POLL_MS;
    const exp = Math.min(signFailures, 4);
    return Math.min(30000, 4000 * Math.pow(2, exp - 1));
}

function fetchHtml(url, redirects = 0) {
    return new Promise((resolve, reject) => {
        if (redirects > 4) return reject(new Error('too_many_redirects'));

        const req = https.get(url, {
            headers: {
                'User-Agent': 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36',
                'Accept': 'text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8',
                'Accept-Language': 'en-US,en;q=0.9'
            }
        }, (res) => {
            if (res.statusCode >= 300 && res.statusCode < 400 && res.headers.location) {
                const nextUrl = new URL(res.headers.location, url).toString();
                res.resume();
                return resolve(fetchHtml(nextUrl, redirects + 1));
            }

            let body = '';
            res.setEncoding('utf8');
            res.on('data', (chunk) => { body += chunk; });
            res.on('end', () => resolve(body));
        });

        req.on('error', reject);
        req.setTimeout(WEB_TIMEOUT_MS, () => {
            req.destroy(new Error('fetch_timeout'));
        });
    });
}

async function checkLiveFromWeb(username) {
    const html = await fetchHtml(`https://www.tiktok.com/@${encodeURIComponent(username)}/live?_t=${Date.now()}`);

    // Szigorúan csak a liveRoomUserInfo / roomInfo blokkban nézzük a status értéket
    const statusMatch =
        html.match(/"liveRoomUserInfo"\s*:\s*\{[\s\S]*?"status"\s*:\s*(\d+)/) ||
        html.match(/"roomInfo"\s*:\s*\{[\s\S]*?"status"\s*:\s*(\d+)/);

    const status = statusMatch ? Number(statusMatch[1]) : null;
    const roomMatch =
        html.match(/"liveRoomUserInfo"\s*:\s*\{[\s\S]*?"roomId"\s*:\s*"(\d+)"/) ||
        html.match(/"roomInfo"\s*:\s*\{[\s\S]*?"roomId"\s*:\s*"(\d+)"/);
    const roomId = roomMatch && roomMatch[1] !== '0' ? roomMatch[1] : null;

    dbg('web', { len: html.length, status, roomId });

    if ((status === 1 || status === 2) && roomId) {
    return roomId;
    }
    return null;
}

function extractUser(data) {
    const u = data?.user || data || {};
    const uniqueId = u.displayId || u.uniqueId || data?.uniqueId || L.viewer;
    const nickname = u.nickname || data?.nickname || uniqueId;
    const avatarUrl =
        u.profilePictureUrl ||
        u.avatarThumb?.urlList?.[0] ||
        u.avatarMedium?.urlList?.[0] ||
        data?.profilePictureUrl ||
        '';
    return { user: nickname, uniqueId, avatarUrl };
}

function extractGiftImage(data) {
    return (
        data?.giftDetails?.giftImage?.urlList?.[0] ||
        data?.gift?.icon?.urlList?.[0] ||
        data?.gift?.image?.urlList?.[0] ||
        data?.giftPictureUrl ||
        ''
    );
}

function emitGift(data) {
    const { user, uniqueId } = extractUser(data);
    const giftId = Number(data?.giftId ?? data?.gift?.id ?? 0);
    const giftName =
        data?.giftDetails?.giftName ||
        data?.gift?.name ||
        data?.giftName ||
        (giftId > 0 ? `Gift #${giftId}` : L.gift);
    const coins = Math.max(1, Number(
        data?.giftDetails?.diamondCount ?? data?.gift?.diamondCount ?? data?.diamondCount ?? 1
    ));
    const count = Math.max(1, Number(data?.repeatCount ?? 1));

    emit({
        type: 'gift',
        user,
        userId: uniqueId,
        giftId,
        giftName,
        giftImageUrl: extractGiftImage(data),
        count,
        coins
    });
}

function handleGift(data) {
    const giftType = data?.giftDetails?.giftType ?? data?.gift?.giftType ?? data?.giftType;
    const { uniqueId } = extractUser(data);
    const giftId = Number(data?.giftId ?? data?.gift?.id ?? 0);
    const key = `${uniqueId}:${giftId}:${data?.groupId ?? ''}`;

    const pending = pendingStreaks.get(key);
    if (pending) {
        clearTimeout(pending);
        pendingStreaks.delete(key);
    }

    if (data?.repeatEnd || giftType === 0) { emitGift(data); return; }
    if (giftType === 1) return;

    const timer = setTimeout(() => { pendingStreaks.delete(key); emitGift(data); }, GIFT_STREAK_IDLE_MS);
    pendingStreaks.set(key, timer);
}

function createClient(hooks) {
    let streamEndedByHost = false;
    let confirmedOnline = false;

    const conn = new TikTokClient(rawChannel, {
        signApiKey,
        fetchRoomInfoOnConnect: false,
        enableExtendedGiftInfo: false,
        processInitialData: false,
        requestPollingIntervalMs: 1500,
        wsClientParams: { timeout: 30000 },
        webClientParams: { timeout: 30000 }
    });

    conn.on(WebcastEvent.CHAT, (data) => {
        const { user, uniqueId } = extractUser(data);
        const text = (data?.content ?? data?.comment ?? '').toString().trim();
        if (text) emit({ type: 'chat', user, userId: uniqueId, text });
    });

    conn.on(WebcastEvent.GIFT, handleGift);

    conn.on(WebcastEvent.FOLLOW, (data) => {
        const { user, avatarUrl } = extractUser(data);
        emit({ type: 'follow', user, avatarUrl });
    });

    conn.on(WebcastEvent.LIKE, (data) => {
    const { user, uniqueId } = extractUser(data);
        emit({
            type: 'like',
            user,
            userId: uniqueId,
            count: Math.max(0, Number(data?.count ?? data?.likeCount ?? data?.like_count ?? 1)),
            totalLikes: Number(data?.total ?? data?.totalLikeCount ?? data?.total_like_count ?? 0)
        });
    });

    conn.on(WebcastEvent.STREAM_END, () => {
        streamEndedByHost = true;
        dbg('event', 'streamEnd');
        hooks?.onStreamEnd?.();
    });

    conn.on(ControlEvent.DISCONNECTED, () => {
        dbg('event', { disconnected: true, confirmedOnline, streamEndedByHost });
        hooks?.onDisconnected?.();
        if (isShuttingDown || !confirmedOnline) return;
        emitStatus('waiting', streamEndedByHost ? L.stream_ended : L.disconnected_retry);
    });

    conn.on(ControlEvent.ERROR, (err) => {
        const msg = err?.exception?.message || err?.info || err?.message || String(err);
        const signIssue = isSignError(msg);
        if (signIssue) signFailures += 1;
        dbg('event', { error: msg, confirmedOnline, signFailures });
        hooks?.onError?.(msg, signIssue);
        if (!msg.includes('Timed out') && !signIssue) {
            emit({ type: 'error', message: msg });
        }
    });

    conn.markOnline = () => { confirmedOnline = true; };
    return conn;
}

(async () => {
    let lastWaitingEmitted = true;
    emitStatus('waiting', '');

    while (!isShuttingDown) {
        let lastWasSignIssue = false;

        try {
            if (activeConnection) {
                try { await activeConnection.disconnect(); } catch {}
                activeConnection = null;
            }

            // 1. Alvó ellenőrzés: amíg a weboldal nem mond status: 2-t, nem hívjuk a connect()-et
            const webRoomId = await checkLiveFromWeb(rawChannel).catch((e) => {
                dbg('web_err', String(e?.message || e));
                return null;
            });

            if (!webRoomId) {
                if (!lastWaitingEmitted) {
                    emitStatus('waiting', '');
                    lastWaitingEmitted = true;
                }
                await sleep(SLEEP_POLL_MS);
                continue;
            }

            // 2. Ha tényleg élő (status: 2), rácsatlakozunk a connectorral
            let earlyAbort = false;
            const conn = createClient({
                onStreamEnd: () => { earlyAbort = true; },
                onDisconnected: () => { earlyAbort = true; },
                onError: (_, signIssue) => { lastWasSignIssue = Boolean(signIssue); }
            });
            activeConnection = conn;

            const state = await conn.connect();
            const roomId = state?.roomId ? String(state.roomId) : webRoomId;

            if (earlyAbort || !roomId || isShuttingDown) {
                try { await conn.disconnect(); } catch {}
                await sleep(SLEEP_POLL_MS);
                continue;
            }

            const settled = await Promise.race([
                sleep(ONLINE_SETTLE_MS).then(() => true),
                new Promise((resolve) => {
                    conn.once(ControlEvent.DISCONNECTED, () => resolve(false));
                    conn.once(WebcastEvent.STREAM_END, () => resolve(false));
                })
            ]);

            if (!settled || isShuttingDown) {
                try { await conn.disconnect(); } catch {}
                await sleep(SLEEP_POLL_MS);
                continue;
            }

            signFailures = 0;
            lastWaitingEmitted = false;
            conn.markOnline();
            emitStatus('online', L.connected(rawChannel, roomId), roomId);

            await new Promise((resolve) => {
                conn.once(ControlEvent.DISCONNECTED, resolve);
            });
        } catch (err) {
            const msg = err?.message || String(err);
            const signIssue = lastWasSignIssue || isSignError(msg);
            if (signIssue && !lastWasSignIssue) signFailures += 1;
            dbg('catch', { msg, signIssue, signFailures });

            if (!lastWaitingEmitted) {
                emitStatus('waiting', '');
                lastWaitingEmitted = true;
            }

            if (!isShuttingDown) {
                await sleep(getBackoffMs(signIssue));
                continue;
            }
        }

        if (!isShuttingDown) {
            await sleep(SLEEP_POLL_MS);
        }
    }
})();

async function shutdown() {
    isShuttingDown = true;
    for (const t of pendingStreaks.values()) clearTimeout(t);
    pendingStreaks.clear();
    emitStatus('offline', '');
    if (activeConnection) {
        try { await activeConnection.disconnect(); } catch {}
    }
    process.exit(0);
}

process.on('SIGINT', shutdown);
process.on('SIGTERM', shutdown);
process.stdin.resume();
process.stdin.on('end', shutdown);
process.stdin.on('close', shutdown);