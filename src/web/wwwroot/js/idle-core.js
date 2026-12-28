// The timing decisions behind the idle prompt. No DOM or network here: the clock and storage are passed in, so
// this can be tested with Node (src/test/js).

export const activityKey = 'notary.idle.activity';
export const reportIntervalMs = 30000;

export function createIdleTracker({ sessionId, idleMs, countdownMs, now, storage }) {
    let lastActivity = now();
    let lastReport = null;
    let unreported = false;

    // Storage can be unavailable or full; each tab then keeps time on its own
    function readShared() {
        try {
            const shared = JSON.parse(storage.getItem(activityKey));
            return shared && Number.isFinite(shared.at) ? shared : null;
        } catch {
            return null;
        }
    }

    function record() {
        lastActivity = now();
        unreported = true;
        try {
            storage.setItem(activityKey, JSON.stringify({ session: sessionId, at: lastActivity }));
        } catch {
            // See readShared
        }
    }

    // Activity in any tab counts, because every tab shares the sign-in cookie
    function status() {
        const last = Math.max(lastActivity, readShared()?.at ?? 0);
        const elapsed = now() - last;

        if (elapsed >= idleMs + countdownMs) {
            return { phase: 'expired', remainingMs: 0 };
        }

        return elapsed >= idleMs
            ? { phase: 'prompting', remainingMs: idleMs + countdownMs - elapsed }
            : { phase: 'active', remainingMs: idleMs - elapsed };
    }

    return {
        status,

        // Loading a page is activity, unless this same session is already being prompted or has run out of time,
        // as when a discarded tab is restored
        start() {
            const shared = readShared();
            if (shared && shared.session === sessionId) {
                lastActivity = shared.at;
                if (status().phase !== 'active') {
                    return status();
                }
            }

            record();
            return status();
        },

        // Input counts only while the user has not yet been prompted
        activity() {
            const current = status();
            if (current.phase !== 'active') {
                return current;
            }

            record();
            return status();
        },

        // The "Yes" button
        stayActive() {
            if (status().phase !== 'expired') {
                record();
                lastReport = null;
            }

            return status();
        },

        // Whether the server should be told of activity now
        takeReport() {
            if (!unreported || status().phase === 'expired'
                || (lastReport !== null && now() - lastReport < reportIntervalMs)) {
                return false;
            }

            unreported = false;
            lastReport = now();
            return true;
        },

        reportFailed() {
            unreported = true;
        }
    };
}
