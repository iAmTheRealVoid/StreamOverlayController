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
        stream_starting: 'Élő adás indulóban, csatlakozás folyamatban...',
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
        stream_starting: 'Live stream is starting, connecting...',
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
        stream_starting: 'Livestream startet, Verbindung wird hergestellt...',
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

const GIFT_STREAK_IDLE_MS = 4000;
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
        fetchRoomInfoOnConnect: true,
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
        if (!msg.includes('Timed out')) {
            emit({ type: 'error', message: msg });
        }
    });

    conn.markConfirmedOnline = () => { isConfirmedOnline = true; };
    return conn;
}

(async () => {
    let lastWaitingState = '';
    let lastRoomDebugKey = '';
    let lastConnectErr = '';

    while (!isShuttingDown) {
        try {
            if (activeConnection) {
                try { await activeConnection.disconnect(); } catch {}
                activeConnection = null;
            }

            const conn = createClient();
            activeConnection = conn;

            let endedEarly = false;
            const onEarlyEnd = () => { endedEarly = true; };
            conn.once(WebcastEvent.STREAM_END, onEarlyEnd);
            conn.once(ControlEvent.DISCONNECTED, onEarlyEnd);

            const state = await conn.connect();
            const statusCode = Number(state?.roomInfo?.status_code ?? 0);
            const roomStatus = state?.roomInfo?.data?.status ?? '';
            const roomDebugKey = `${statusCode}:${roomStatus}`;

            if (roomDebugKey !== lastRoomDebugKey) {
                lastRoomDebugKey = roomDebugKey;
                process.stderr.write(`[debug:room] ${JSON.stringify(state?.roomInfo).slice(0, 500)}\n`);
            }

            if (statusCode === 4003110 || statusCode === 10002 || statusCode === 0) {
                conn.removeListener(WebcastEvent.STREAM_END, onEarlyEnd);
                conn.removeListener(ControlEvent.DISCONNECTED, onEarlyEnd);
                try { await conn.disconnect(); } catch {}

                const nextState = statusCode === 10002 ? 'starting' : 'waiting';
                if (lastWaitingState !== nextState) {
                    emitStatus('waiting', nextState === 'starting' ? L.stream_starting : '');
                    lastWaitingState = nextState;
                }
                await sleep(3000);
                continue;
            }

            await sleep(1500);

            conn.removeListener(WebcastEvent.STREAM_END, onEarlyEnd);
            conn.removeListener(ControlEvent.DISCONNECTED, onEarlyEnd);

            if (endedEarly || isShuttingDown) {
                if (lastWaitingState !== 'waiting') {
                    emitStatus('waiting', '');
                    lastWaitingState = 'waiting';
                }
                await sleep(3000);
                continue;
            }

            const resolvedId = state?.roomId ? String(state.roomId) : '';
            lastWaitingState = '';
            lastRoomDebugKey = '';
            lastConnectErr = '';
            conn.markConfirmedOnline();
            emitStatus('online', L.connected(rawChannel, resolvedId || '?'), resolvedId);

            await new Promise((resolve) => {
                conn.once(ControlEvent.DISCONNECTED, resolve);
            });
        } catch (err) {
            const msg = err?.message || String(err);
            if (msg !== lastConnectErr) {
                lastConnectErr = msg;
                process.stderr.write(`[debug:connect] ${msg}\n`);
            }
            if (lastWaitingState !== 'waiting') {
                emitStatus('waiting', '');
                lastWaitingState = 'waiting';
            }
        }

        if (!isShuttingDown) {
            await sleep(3000);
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