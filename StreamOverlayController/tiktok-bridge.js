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
        too_many_redirects: 'Túl sok átirányítás a TikTok oldalon.',
        fetch_timeout: 'Időtúllépés a TikTok oldal lekérésekor.',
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
        too_many_redirects: 'Too many redirects on TikTok page.',
        fetch_timeout: 'Timeout while fetching TikTok page.',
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
        too_many_redirects: 'Zu viele Weiterleitungen auf der TikTok-Seite.',
        fetch_timeout: 'Zeitüberschreitung beim Abrufen der TikTok-Seite.',
        viewer: 'Zuschauer',
        gift: 'Geschenk',
        stream_ended: 'Livestream beendet. Warte auf den nächsten Stream...',
        disconnected_retry: 'Verbindung unterbrochen, erneutes Verbinden...',
        connected: (ch, id) => `Erfolgreich verbunden: @${ch} (Room ID: ${id})`
    }
};

const L = I18N[appLang] || I18N.hu;

if (SignConfig && signApiKey) {
    SignConfig.apiKey = signApiKey;
}

if (RouteConfig) {
    RouteConfig.fetchRoomGifts = async () => ({});
    RouteConfig.fetchRoomGiftsFromProvider = async () => ({});
}

function debugDump(label, data) {
    try {
        const text = JSON.stringify(data, (_, v) => (typeof v === 'bigint' ? v.toString() : v));
        process.stderr.write(`[debug:${label}] ${text.slice(0, 3000)}\n`);
    } catch {}
}

function emit(payload) {
    process.stdout.write(JSON.stringify(payload) + '\n');
}

function emitStatus(state, message = '', roomId = '') {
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

function sleep(ms) {
    return new Promise((resolve) => setTimeout(resolve, ms));
}

function fetchHtml(url, redirects = 0) {
    return new Promise((resolve, reject) => {
        if (redirects > 5) return reject(new Error(L.too_many_redirects));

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
        req.setTimeout(12000, () => {
            req.destroy(new Error(L.fetch_timeout));
        });
    });
}

async function resolveRoomIdFromWeb(username) {
    const html = await fetchHtml(`https://www.tiktok.com/@${encodeURIComponent(username)}/live`);
    const anyRoom = html.match(/roomId["']?\s*[:=]\s*["']?(\d{5,})/i) || html.match(/room_id["']?\s*[:=]\s*["']?(\d{5,})/i);
    const anyStatus = html.match(/"status"\s*:\s*(\d+)/);
    process.stderr.write(`[debug:web] len=${html.length} status=${anyStatus ? anyStatus[1] : 'none'} room=${anyRoom ? anyRoom[1] : 'none'}\n`);

    const statusMatch =
        html.match(/"liveRoomUserInfo"\s*:\s*\{[\s\S]*?"status"\s*:\s*(\d+)/) ||
        html.match(/"roomInfo"\s*:\s*\{[\s\S]*?"status"\s*:\s*(\d+)/);

    if (statusMatch && Number(statusMatch[1]) !== 2) {
        return null;
    }

    const hasActiveLiveStatus = /"status"\s*:\s*2\b/.test(html);
    if (!hasActiveLiveStatus) {
        return null;
    }

    const patterns = [
        /"liveRoomUserInfo"\s*:\s*\{[\s\S]*?"roomId"\s*:\s*"(\d+)"/,
        /"roomId"\s*:\s*"(\d+)"/,
        /"room_id"\s*:\s*"(\d+)"/,
        /room_id=(\d+)/
    ];

    for (const pattern of patterns) {
        const match = html.match(pattern);
        if (match && match[1] && match[1] !== '0') {
            return match[1];
        }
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

let activeConnection = null;
let isShuttingDown = false;
let lastStreamEndedAt = 0;

const GIFT_STREAK_IDLE_MS = 4000;
const STREAM_END_COOLDOWN_MS = 15000;
const pendingStreaks = new Map();

function emitGift(data) {
    const { user, uniqueId } = extractUser(data);
    const giftId = Number(data?.giftId ?? data?.gift?.id ?? 0);
    const giftName =
        data?.giftDetails?.giftName ||
        data?.gift?.name ||
        data?.giftName ||
        (giftId > 0 ? `Gift #${giftId}` : L.gift);
    const coins = Math.max(1, Number(
        data?.giftDetails?.diamondCount ??
        data?.gift?.diamondCount ??
        data?.diamondCount ??
        1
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
    if (process.env.BRIDGE_DEBUG) debugDump('gift', data);

    const giftType = data?.giftDetails?.giftType ?? data?.gift?.giftType ?? data?.giftType;
    const { uniqueId } = extractUser(data);
    const giftId = Number(data?.giftId ?? data?.gift?.id ?? 0);
    const key = `${uniqueId}:${giftId}:${data?.groupId ?? ''}`;

    const pending = pendingStreaks.get(key);
    if (pending) {
        clearTimeout(pending);
        pendingStreaks.delete(key);
    }

    if (data?.repeatEnd) { emitGift(data); return; }
    if (giftType === 1) { return; }
    if (giftType === 0) { emitGift(data); return; }

    const timer = setTimeout(() => { pendingStreaks.delete(key); emitGift(data); }, GIFT_STREAK_IDLE_MS);
    pendingStreaks.set(key, timer);
}

function createClient() {
    let streamEndedByHost = false;
    let isConfirmedOnline = false;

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
        if (!text) return;

        emit({
            type: 'chat',
            user,
            userId: uniqueId,
            text
        });
    });

    conn.on(WebcastEvent.GIFT, handleGift);

    conn.on(WebcastEvent.FOLLOW, (data) => {
        const { user, avatarUrl } = extractUser(data);
        emit({
            type: 'follow',
            user,
            avatarUrl
        });
    });

    conn.on(WebcastEvent.LIKE, (data) => {
        const { user, uniqueId } = extractUser(data);
        const count = Math.max(1, Number(data?.likeCount ?? 1));
        const totalLikes = Number(data?.totalLikeCount ?? 0);

        emit({
            type: 'like',
            user,
            userId: uniqueId,
            count,
            totalLikes
        });
    });

    conn.on(WebcastEvent.STREAM_END, () => {
        streamEndedByHost = true;
        lastStreamEndedAt = Date.now();
    });

    conn.on(ControlEvent.DISCONNECTED, () => {
        if (isShuttingDown || !isConfirmedOnline) return;

        if (streamEndedByHost) {
            emitStatus('waiting', L.stream_ended);
        } else {
            emitStatus('waiting', L.disconnected_retry);
        }
    });

    conn.on(ControlEvent.ERROR, (err) => {
        const msg = err?.exception?.message || err?.info || err?.message || String(err);
        const inCooldown = lastStreamEndedAt > 0 && (Date.now() - lastStreamEndedAt) < STREAM_END_COOLDOWN_MS;
        if (inCooldown && msg.includes('illegal secret key')) return;
        if (!msg.includes('Timed out')) {
            emit({ type: 'error', message: msg });
        }
    });

    conn.markConfirmedOnline = () => { isConfirmedOnline = true; };
    return conn;
}

(async () => {
    let lastWaitingEmitted = false;

    while (!isShuttingDown) {
        const getSleepMs = () => {
            const inCooldown = lastStreamEndedAt > 0 && (Date.now() - lastStreamEndedAt) < STREAM_END_COOLDOWN_MS;
            return inCooldown ? STREAM_END_COOLDOWN_MS : 1200;
        };

        try {
            if (activeConnection) {
                try { await activeConnection.disconnect(); } catch {}
                activeConnection = null;
            }

            const webRoomId = await Promise.race([
                resolveRoomIdFromWeb(rawChannel).catch(() => null),
                sleep(1100).then(() => null)
            ]);

            if (!webRoomId && !lastWaitingEmitted) {
                emitStatus('waiting', '');
                lastWaitingEmitted = true;
            }

            const conn = createClient();
            activeConnection = conn;

            let endedEarly = false;
            let earlyErrorMsg = '';
            const onEarlyEnd = () => { endedEarly = true; };
            const onEarlyError = (err) => {
                earlyErrorMsg = String(err?.exception?.message || err?.info || err?.message || err || '');
            };

            conn.once(WebcastEvent.STREAM_END, onEarlyEnd);
            conn.once(ControlEvent.DISCONNECTED, onEarlyEnd);
            conn.once(ControlEvent.ERROR, onEarlyError);

            const state = await conn.connect();
            await sleep(webRoomId ? 350 : 650);

            conn.removeListener(WebcastEvent.STREAM_END, onEarlyEnd);
            conn.removeListener(ControlEvent.DISCONNECTED, onEarlyEnd);
            conn.removeListener(ControlEvent.ERROR, onEarlyError);

            const isTransientReject =
                earlyErrorMsg.includes('10002') ||
                earlyErrorMsg.toLowerCase().includes('internal error');

            if (endedEarly || isTransientReject || isShuttingDown) {
                try { await conn.disconnect(); } catch {}
                if (!lastWaitingEmitted) {
                    emitStatus('waiting', '');
                    lastWaitingEmitted = true;
                }
                await sleep(getSleepMs());
                continue;
            }

            const resolvedId = state?.roomId ? String(state.roomId) : (webRoomId || '');
            if (!resolvedId) {
                try { await conn.disconnect(); } catch {}
                if (!lastWaitingEmitted) {
                    emitStatus('waiting', '');
                    lastWaitingEmitted = true;
                }
                await sleep(getSleepMs());
                continue;
            }

            lastWaitingEmitted = false;
            conn.markConfirmedOnline();
            emitStatus('online', L.connected(rawChannel, resolvedId), resolvedId);

            await new Promise((resolve) => {
                conn.once(ControlEvent.DISCONNECTED, resolve);
            });
        } catch (err) {
            const msg = err?.message || String(err);
            const inCooldown = lastStreamEndedAt > 0 && (Date.now() - lastStreamEndedAt) < STREAM_END_COOLDOWN_MS;
            const isBenignWebMiss = msg.includes('tiktok.com/@') || msg.includes('fetch_timeout') || msg.includes('too_many_redirects');

            if (process.env.BRIDGE_DEBUG && !(inCooldown && msg.includes('illegal secret key'))) {
                process.stderr.write(`[debug:connect] ${msg}\n`);
            } else if (!isBenignWebMiss && !(inCooldown && msg.includes('illegal secret key'))) {
                emit({ type: 'error', message: msg });
            }

            if (!lastWaitingEmitted) {
                emitStatus('waiting', '');
                lastWaitingEmitted = true;
            }
        }

        if (!isShuttingDown) {
            await sleep(getSleepMs());
        }
    }
})();

async function shutdown() {
    isShuttingDown = true;
    for (const timer of pendingStreaks.values()) {
        clearTimeout(timer);
    }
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