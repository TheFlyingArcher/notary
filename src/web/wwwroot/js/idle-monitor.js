// Watches for real input, shares it between tabs, reports it to the server and logs out when time runs out. It keeps
// its own time, so logout still happens when the Blazor connection is gone; Blazor only draws the prompt.
import { activityKey, createIdleTracker } from './idle-core.js';

const logoutKey = 'notary.idle.logout';
// Bare mouse movement is deliberately absent
const inputEvents = ['pointerdown', 'keydown', 'wheel', 'scroll', 'touchstart', 'popstate'];

let stopCurrent = null;
let current = null;

export function start(dotNet, { sessionId, idleMs, countdownMs }) {
    stop();

    const tracker = createIdleTracker({ sessionId, idleMs, countdownMs, now: Date.now, storage: window.localStorage });
    let leaving = false;
    let prompting = false;
    let lastInput = 0;

    const address = path => new URL(path, document.baseURI);

    // Every tab follows, so none is left showing a signed-in page
    function announceLogout() {
        try {
            window.localStorage.setItem(logoutKey, String(Date.now()));
        } catch {
            // Each tab then logs out on its own timer
        }
    }

    function logOut(announce = true) {
        if (leaving) {
            return;
        }

        leaving = true;
        if (announce) {
            announceLogout();
        }

        window.location.assign(address('Authenticate/Logout'));
    }

    // A call fails when the circuit is down; the timer still logs out
    const callBlazor = (method, ...args) => dotNet.invokeMethodAsync(method, ...args).catch(() => { });

    function apply(state) {
        if (leaving) {
            return;
        }

        if (state.phase === 'expired') {
            logOut();
        } else if (state.phase === 'prompting') {
            prompting = true;
            callBlazor('ShowPrompt', Math.ceil(state.remainingMs / 1000));
        } else if (prompting) {
            prompting = false;
            callBlazor('HidePrompt');
        }
    }

    async function report() {
        if (leaving || !tracker.takeReport()) {
            return;
        }

        try {
            const response = await fetch(address('api/session/activity'), {
                method: 'POST',
                headers: { 'X-Notary-Activity': '1' },
                credentials: 'same-origin'
            });

            if (response.status === 401) {
                logOut();
            } else if (!response.ok) {
                tracker.reportFailed();
            }
        } catch {
            tracker.reportFailed();
        }
    }

    function tick() {
        apply(tracker.status());
        report();
    }

    function onInput() {
        // Scrolling fires continuously; once a second is enough, but never skip the check after a long gap
        const time = Date.now();
        if (time - lastInput < 1000) {
            return;
        }

        lastInput = time;
        apply(tracker.activity());
        report();
    }

    function onStorage(event) {
        if (event.key === logoutKey) {
            logOut(false);
        } else if (event.key === activityKey) {
            apply(tracker.status());
        }
    }

    // The "Log Out" link in the navigation menu
    function onClick(event) {
        if (event.target.closest?.('a[href$="Authenticate/Logout"]')) {
            announceLogout();
        }
    }

    const listening = [
        ...inputEvents.map(name => [window, name, onInput]),
        [window, 'storage', onStorage],
        [window, 'focus', tick],
        [window, 'pageshow', tick],
        [document, 'visibilitychange', tick],
        [document, 'click', onClick]
    ];
    listening.forEach(([target, name, handler]) => target.addEventListener(name, handler, { capture: true, passive: true }));
    const timer = window.setInterval(tick, 1000);

    stopCurrent = () => {
        window.clearInterval(timer);
        listening.forEach(([target, name, handler]) => target.removeEventListener(name, handler, { capture: true }));
    };
    current = {
        stayActive() {
            apply(tracker.stayActive());
            report();
        },
        logOut: () => logOut()
    };

    apply(tracker.start());
    report();
}

export const stayActive = () => current?.stayActive();

export const logOut = () => current?.logOut();

export function stop() {
    stopCurrent?.();
    stopCurrent = null;
    current = null;
}
